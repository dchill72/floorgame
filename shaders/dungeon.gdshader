shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

// Base colour tint — rooms warm, hallways cool (set from MeshBuilder)
uniform vec4  albedo        : source_color      = vec4(1.0, 1.0, 1.0, 1.0);
// How many Voronoi cells fit per world unit (larger = smaller stones)
uniform float stone_scale   : hint_range(0.2, 4.0)  = 1.2;
// Fraction of the cell edge used for the mortar gap (0 = knife-edge, 0.4 = fat grout)
uniform float mortar_width  : hint_range(0.01, 0.4) = 0.12;
// How aggressively the height gradient perturbs the lighting normal
uniform float bump_strength : hint_range(0.0, 10.0) = 4.0;

varying vec3 world_pos;
varying vec3 world_nrm;

void vertex() {
    vec4 wp   = MODEL_MATRIX * vec4(VERTEX, 1.0);
    world_pos = wp.xyz;
    world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

// ── Noise primitives ──────────────────────────────────────────────────────────

vec2 hash2(vec2 p) {
    p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
    return fract(sin(p) * 43758.5453);
}

float hash1(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float vnoise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);  // smoothstep
    return mix(mix(hash1(i),              hash1(i + vec2(1, 0)), u.x),
               mix(hash1(i + vec2(0, 1)), hash1(i + vec2(1, 1)), u.x), u.y);
}

// 5-octave FBM with slight rotation between octaves to break axis alignment
float fbm(vec2 p) {
    float v = 0.0, a = 0.5;
    mat2  r = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)); // ~37° rotation
    for (int i = 0; i < 5; i++) {
        v += a * vnoise(p);
        p  = r * p * 2.1;
        a *= 0.5;
    }
    return v;
}

// Voronoi: returns (F2 - F1 edge distance, per-cell random id)
// F2-F1 gives a clean ridge at every cell boundary — perfect for mortar seams.
vec2 voronoi(vec2 p) {
    vec2  ip = floor(p), fp = fract(p);
    float f1 = 8.0, f2 = 8.0;
    vec2  best = vec2(0.0);

    for (int x = -2; x <= 2; x++)
    for (int y = -2; y <= 2; y++) {
        vec2 g = vec2(float(x), float(y));
        // Relax feature point toward cell centre so stones aren't pin-sharp
        vec2 o = 0.5 + 0.48 * sin(TAU * hash2(ip + g));
        vec2 r = g + o - fp;
        float d = dot(r, r);
        if (d < f1) { f2 = f1; f1 = d; best = ip + g; }
        else if (d < f2) { f2 = d; }
    }
    return vec2(sqrt(f2) - sqrt(f1), hash1(best));
}

// ── Stone surface ─────────────────────────────────────────────────────────────
// Samples colour and height for a single 2-D projection plane.

vec4 stone_sample(vec2 uv) {
    vec2  vor  = voronoi(uv);
    float edge = vor.x;  // 0 at seam, grows as you move into stone interior
    float cid  = vor.y;  // stable per-stone random value in [0, 1]

    // Mortar mask: zero in grout, one on stone face
    float mask = smoothstep(0.0, mortar_width, edge);

    // Subtle per-stone warm/cool colour variation (±8 % of base)
    float cv   = cid * 0.16 - 0.08;

    // FBM surface texture — shift origin by cid so adjacent stones aren't coherent
    float surf = fbm(uv * 3.5 + cid * 17.3);

    // Height field: stone raised above mortar; FBM adds micro-bumps on each block
    float h = mask * (0.45 + surf * 0.55);

    // Colours
    vec3 stone_c  = albedo.rgb * (0.88 + cv + surf * 0.14);
    vec3 mortar_c = mix(vec3(0.22, 0.20, 0.19), albedo.rgb, 0.25) * 0.55;
    vec3 col      = mix(mortar_c, stone_c, mask);

    return vec4(col, h);
}

// ── Fragment ──────────────────────────────────────────────────────────────────

void fragment() {
    // Triplanar blend weights — high power keeps each face's projection dominant
    // and prevents visible blending seams at 45° angles.
    vec3 blend = pow(abs(world_nrm), vec3(8.0));
    blend /= max(blend.x + blend.y + blend.z, 0.001);

    // Sample stone on all three axis planes then blend
    float s   = stone_scale;
    vec4 sxz  = stone_sample(world_pos.xz * s);  // floor / ceiling
    vec4 sxy  = stone_sample(world_pos.xy * s);  // N/S walls
    vec4 syz  = stone_sample(world_pos.yz * s);  // E/W walls

    vec3  col = sxz.rgb * blend.y + sxy.rgb * blend.z + syz.rgb * blend.x;
    float h   =  sxz.w * blend.y +  sxy.w  * blend.z +  syz.w  * blend.x;

    // Derive a perturbed world-space normal from the height field gradient.
    // Using dFdx/dFdy on world_pos gives the exact geometric tangent and
    // bitangent for this fragment, no pre-computed tangent attributes needed.
    vec3  ddx = dFdx(world_pos);
    vec3  ddy = dFdy(world_pos);
    float dhx = dFdx(h);
    float dhy = dFdy(h);

    vec3 wn = normalize(world_nrm);
    vec3 t  = normalize(ddx - dot(ddx, wn) * wn);   // tangent, orthogonal to normal
    vec3 bt = normalize(ddy - dot(ddy, wn) * wn);   // bitangent, orthogonal to normal
    vec3 bn = normalize(wn - dhx * bump_strength * t
                           - dhy * bump_strength * bt);

    // Convert bumped world-space normal to view space for Godot's lighting
    NORMAL    = normalize((VIEW_MATRIX * vec4(bn, 0.0)).xyz);
    ALBEDO    = col;
    ROUGHNESS = mix(0.97, 0.76, h);  // mortar rougher than raised stone face
    METALLIC  = 0.0;
    SPECULAR  = 0.08;                // faint specular — damp dungeon stone
}
