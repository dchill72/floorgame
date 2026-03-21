shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;

// Base tint of the water surface
uniform vec3  water_color   : source_color = vec3(0.10, 0.28, 0.40);
// Base opacity — 0 = invisible, 1 = fully opaque
uniform float alpha         : hint_range(0.0, 1.0) = 0.42;
// Extra opacity added at glancing angles (Fresnel) — makes edges look more solid
uniform float fresnel_str   : hint_range(0.0, 1.0) = 0.28;
// Surface smoothness — lower = shinier, higher = more diffuse
uniform float roughness     : hint_range(0.0, 1.0) = 0.12;
// How fast the ripple pattern travels across the surface (0 = frozen, 1 = default)
uniform float wave_speed    : hint_range(0.0, 5.0) = 0.05;
// How fast each wave's direction slowly rotates — prevents a locked grid pattern (0 = fixed directions)
uniform float rotation_speed : hint_range(0.0, 1.0) = 0.05;
// Spatial frequency of ripples — higher = tighter, smaller waves
uniform float wave_scale    : hint_range(0.1, 10.0) = 4.5;
// Self-glow intensity — keeps water visible in unlit areas of the dungeon
uniform float emission_str  : hint_range(0.0, 1.0) = 0.10;

varying vec2 world_xz;

void vertex() {
    vec4 world = MODEL_MATRIX * vec4(VERTEX, 1.0);
    world_xz = world.xz;
}

void fragment() {
    // Three wave directions rotating at different incommensurate rates (1.0 : 0.74 : 1.22).
    // Start 120° apart so no single direction dominates at launch.
    // d2 counter-rotates to create opposing interference.
    vec2 d1 = vec2(cos(TIME * rotation_speed * 1.00),               sin(TIME * rotation_speed * 0.8));
    vec2 d2 = vec2(cos(-TIME * rotation_speed * 0.74 + 2.09),       sin(-TIME * rotation_speed * 0.74 + 1.09));
    vec2 d3 = vec2(cos(TIME * rotation_speed * 1.22 + 4.19),        sin(TIME * rotation_speed * 1.22 + 2.19));

    // Phase = position projected onto wave direction + time scroll.
    // Scale ratios (1.0, 0.73, 1.30) give each wave a different wavelength for variety.
    // Travel ratios (0.20, 0.13, 0.07) stagger speeds so waves don't move in lockstep.
    float p1 = dot(world_xz, d1) * wave_scale          + TIME * wave_speed * 0.08;
    float p2 = dot(world_xz, d2) * wave_scale * 0.73   + TIME * wave_speed * 0.03;
    float p3 = dot(world_xz, d3) * wave_scale * 1.30   + TIME * wave_speed * 0.01;

    // Normal perturbation = gradient of sin(phase), which points along the wave's travel direction.
    // Amplitudes kept close (0.12, 0.10, 0.08) so no single wave dominates the pattern.
    vec2 norm_xy = cos(p1) * d1 * 0.12
                 + cos(p2) * d2 * 0.10
                 + cos(p3) * d3 * 0.08;

    // NORMAL_MAP is tangent-space packed to [0,1]
    NORMAL_MAP       = normalize(vec3(norm_xy.x, norm_xy.y, 1.0)) * 0.5 + 0.5;
    NORMAL_MAP_DEPTH = 2.0;

    // Fresnel — edges become more opaque at glancing angles
    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);

    ALBEDO    = water_color;
    // Faint self-emission so water is always visible in dark dungeon regardless of light angle
    EMISSION  = water_color * emission_str;
    ROUGHNESS = roughness;
    METALLIC  = 0.0;
    SPECULAR  = 0.9;
    ALPHA     = clamp(alpha + fresnel * fresnel_str, 0.0, 1.0);
}
