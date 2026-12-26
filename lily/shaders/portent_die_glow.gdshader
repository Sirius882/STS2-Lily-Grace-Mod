shader_type canvas_item;
render_mode unshaded;

// Soft outer shape glow hugging the exact alpha silhouette of the texture,
// matching Microsoft Word's Shape Glow look with 70%-100% breathing and
// optional continuous 7-color rainbow perimeter flow.
//
// Coordinate & Padding Convention:
//   Draw this shader on a quad EXPANDED around the die sprite so the outer
//   glow is never clipped at quad borders.
//   The die texture occupies [uv_padding, 1.0 - uv_padding] in both X and Y.
//   Recommended: uv_padding = 0.26 => quad_size = die_size / (1.0 - 2.0 * 0.26)
//   = die_size / 0.48 (~2.083x die_size, centered on the die).
//   At uv_padding = 0.26, die_uv spans [-0.542, 1.542] so glow_size values up
//   to ~0.48 stay completely unclipped. (uv_padding = 0.22 spans [-0.393, 1.393]
//   and is also safe for glow_size = 0.26; 0.26..0.32 gives extra margin.)
//   If draw_source = false (default), draw the crisp die texture on top.
//   If draw_source = true, this shader composites the die on top in one pass.

uniform vec4 glow_color : source_color = vec4(1.0, 0.82, 0.28, 1.0);
uniform float glow_size : hint_range(0.0, 0.5) = 0.26;
uniform float glow_intensity : hint_range(0.0, 4.0) = 1.45;
uniform float saturation_scale : hint_range(0.0, 2.0) = 0.6667;
uniform float breath_speed : hint_range(0.0, 10.0) = 2.4;
uniform float breath_min : hint_range(0.0, 1.0) = 0.70;
uniform float breath_max : hint_range(0.0, 2.0) = 1.00;
uniform float rainbow_flow : hint_range(0.0, 1.0) = 0.0;
uniform float flow_speed : hint_range(-5.0, 5.0) = 0.45;
uniform float phase_offset = 0.0;
uniform float uv_padding : hint_range(0.0, 0.45) = 0.26;
uniform bool draw_source = false;

varying vec4 v_tint;

const float TAU_F = 6.28318530718;
const float GOLDEN_ANGLE = 2.39996322973;
const int SAMPLE_COUNT = 64;

void vertex() {
    v_tint = COLOR;
}

vec4 sample_die_clamped(sampler2D tex, vec2 uv) {
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
        return vec4(0.0);
    }
    return texture(tex, uv);
}

// Smooth 7-stop rainbow palette harmonized for magical crystal/gold UI.
vec3 rainbow_palette(float t) {
    t = fract(t) * 7.0;
    vec3 c0 = vec3(1.00, 0.36, 0.46); // coral rose
    vec3 c1 = vec3(1.00, 0.64, 0.28); // warm amber
    vec3 c2 = vec3(0.99, 0.90, 0.36); // soft gold-yellow
    vec3 c3 = vec3(0.42, 0.92, 0.62); // mint emerald
    vec3 c4 = vec3(0.32, 0.79, 0.98); // sky cyan
    vec3 c5 = vec3(0.62, 0.46, 0.99); // royal violet
    vec3 c6 = vec3(0.95, 0.44, 0.84); // orchid magenta

    if (t < 1.0) return mix(c0, c1, smoothstep(0.0, 1.0, t));
    if (t < 2.0) return mix(c1, c2, smoothstep(0.0, 1.0, t - 1.0));
    if (t < 3.0) return mix(c2, c3, smoothstep(0.0, 1.0, t - 2.0));
    if (t < 4.0) return mix(c3, c4, smoothstep(0.0, 1.0, t - 3.0));
    if (t < 5.0) return mix(c4, c5, smoothstep(0.0, 1.0, t - 4.0));
    if (t < 6.0) return mix(c5, c6, smoothstep(0.0, 1.0, t - 5.0));
    return mix(c6, c0, smoothstep(0.0, 1.0, t - 6.0));
}

void fragment() {
    float span = max(1.0 - 2.0 * uv_padding, 0.001);
    vec2 die_uv = (UV - vec2(uv_padding)) / span;
    vec4 src = sample_die_clamped(TEXTURE, die_uv);

    float glow_alpha = 0.0;
    if (glow_size > 0.0005 && glow_intensity > 0.0005) {
        // Windowed Gaussian factor hits exact 0.0 at r_norm = 1.0 so the halo
        // never produces a rectangular cutoff box.
        float g_edge = exp(-3.4);
        float g_norm = 1.0 / (1.0 - g_edge);

        float center_a = src.a;
        float g_sum = center_a;
        float w_sum = 1.0;
        float prox = center_a;

        for (int i = 0; i < SAMPLE_COUNT; i++) {
            float fi = float(i) + 0.5;
            float r_norm = sqrt(fi / float(SAMPLE_COUNT));
            float ang = fi * GOLDEN_ANGLE;
            vec2 off = vec2(cos(ang), sin(ang)) * (r_norm * glow_size);
            float sa = sample_die_clamped(TEXTURE, die_uv + off).a;

            float w = max(0.0, (exp(-3.4 * r_norm * r_norm) - g_edge) * g_norm);
            g_sum += sa * w;
            w_sum += w;

            // Distance-weighted proximity keeps sharp convex corners (icosahedron tips)
            // just as luminous as flat edges, matching Microsoft Word's outer Shape Glow.
            float p_w = max(0.0, (exp(-2.8 * r_norm * r_norm) - exp(-2.8)) / (1.0 - exp(-2.8)));
            prox = max(prox, sa * p_w);
        }

        float gauss_avg = g_sum / w_sum;
        float combined = mix(clamp(gauss_avg * 1.95, 0.0, 1.0), prox, 0.56);
        glow_alpha = pow(clamp(combined, 0.0, 1.0), 1.32);
    }

    float breath_t = 0.5 + 0.5 * sin(TIME * breath_speed + phase_offset * TAU_F);
    float breath = mix(breath_min, breath_max, breath_t);

    float angle01 = atan(die_uv.y - 0.5, die_uv.x - 0.5) / TAU_F + 0.5;
    vec3 flow_rgb = rainbow_palette(angle01 + TIME * flow_speed + phase_offset);
    vec3 rgb = mix(glow_color.rgb, flow_rgb, clamp(rainbow_flow, 0.0, 1.0));

    // Reduce saturation by 1/3 (saturation_scale = 2/3) while preserving luminance.
    float luma = dot(rgb, vec3(0.2126, 0.7152, 0.0722));
    rgb = clamp(mix(vec3(luma), rgb, saturation_scale), vec3(0.0), vec3(1.0));

    float final_glow_a = clamp(glow_alpha * glow_intensity * breath * glow_color.a, 0.0, 1.0);
    vec4 out_col = vec4(rgb, final_glow_a);

    if (draw_source) {
        // Standard straight-alpha over composite: crisp die on top of soft glow.
        float comp_a = src.a + out_col.a * (1.0 - src.a);
        vec3 comp_rgb = comp_a > 0.0001
            ? (src.rgb * src.a + out_col.rgb * out_col.a * (1.0 - src.a)) / comp_a
            : vec3(0.0);
        out_col = vec4(comp_rgb, comp_a);
    }

    COLOR = out_col * v_tint;
}
