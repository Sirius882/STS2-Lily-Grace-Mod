shader_type canvas_item;
render_mode unshaded;

// Subtle botanical dew shimmer restricted strictly to the d20 alpha silhouette,
// indicating dice blessed/enforced by Garden in Heart (>=16 gold-emerald, <=4 sage-plum).
// Designed to remain understated and never interfere with die legibility, Gate of Heart
// rainbow glow, Next Die markers, hover glow, or intent sweeps.

uniform vec4 rim_color : source_color = vec4(0.46, 0.88, 0.62, 1.0);
uniform vec4 sheen_color : source_color = vec4(1.0, 0.95, 0.68, 1.0);
uniform float intensity : hint_range(0.0, 1.0) = 0.45;
uniform float phase_offset = 0.0;
uniform float cycle_speed : hint_range(0.1, 3.0) = 0.42;

varying vec4 v_tint;

const float TAU_F = 6.28318530718;

void vertex() {
    v_tint = COLOR;
}

void fragment() {
    vec4 src = texture(TEXTURE, UV);
    if (src.a <= 0.02 || intensity <= 0.001) {
        COLOR = vec4(0.0);
    } else {
        // Compute subtle inner rim from neighbor alpha samples inside the die silhouette.
        vec2 tex_step = vec2(0.032);
        float a_n = texture(TEXTURE, UV + vec2(0.0, -tex_step.y)).a;
        float a_s = texture(TEXTURE, UV + vec2(0.0, tex_step.y)).a;
        float a_e = texture(TEXTURE, UV + vec2(tex_step.x, 0.0)).a;
        float a_w = texture(TEXTURE, UV + vec2(-tex_step.x, 0.0)).a;
        float min_n = min(min(a_n, a_s), min(a_e, a_w));
        float inner_rim = clamp(src.a - min_n, 0.0, 1.0);

        float breath = 0.62 + 0.38 * sin(TIME * 2.1 + phase_offset * TAU_F);
        float rim_a = inner_rim * 0.42 * breath;

        // Occasional delicate diagonal dew-glint passing once per ~2.4s cycle.
        float cyc = fract(TIME * cycle_speed + phase_offset);
        float sheen = 0.0;
        if (cyc < 0.32) {
            float t = cyc / 0.32;
            float diag = UV.x * 0.8 + UV.y * 0.6;
            float sweep_pos = mix(-0.25, 1.65, t);
            float sheen_u = (diag - sweep_pos) / 0.095;
            sheen = exp(-(sheen_u * sheen_u)) * sin(t * 3.14159265) * 0.34;
        }

        // Tiny soft highlight crest at upper-left facet (dew drop gleam).
        float d_drop = length(UV - vec2(0.32, 0.28)) / 0.085;
        float dew = exp(-(d_drop * d_drop)) * (0.28 + 0.72 * pow(max(0.0, sin(TIME * 1.6 + phase_offset * 4.3)), 4.0)) * 0.22;

        float out_a = clamp(src.a * (rim_a + sheen + dew) * intensity, 0.0, 0.55);
        vec3 rgb = mix(rim_color.rgb, sheen_color.rgb, clamp((sheen + dew) * 2.2, 0.0, 1.0));
        COLOR = vec4(rgb, out_a) * v_tint;
    }
}
