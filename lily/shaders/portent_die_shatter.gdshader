shader_type canvas_item;
render_mode unshaded;

// Shatters a d20 die texture into 6 crisp asymmetric Voronoi shards that drift
// outward with subtle rotation, exposing clean transparent gaps and coral/crimson
// fracture seams. Keeps the die numeral legible while unmistakably broken open.
//
// Coordinate & Padding Convention:
//   Draw on a padded quad so drifting shards never clip at quad borders.
//   The die texture occupies [uv_padding, 1.0 - uv_padding] in both X and Y.
//   Recommended: uv_padding = 0.14 => quad_size = die_size / (1.0 - 2.0 * 0.14)
//   = die_size / 0.72 (~1.389x die_size, centered on the die).
//   Set uv_padding = 0.0 if drawing inside a tight quad.

uniform float shatter_amount : hint_range(0.0, 1.0) = 0.72;
uniform vec4 seam_color : source_color = vec4(0.92, 0.30, 0.30, 1.0);
uniform vec4 crack_bg_color : source_color = vec4(0.16, 0.04, 0.07, 0.0);
uniform vec4 tint_color : source_color = vec4(1.0, 0.91, 0.89, 1.0);
uniform float seam_width : hint_range(0.0, 0.08) = 0.015;
uniform float max_spread : hint_range(0.0, 0.25) = 0.062;
uniform float max_rotation : hint_range(0.0, 0.6) = 0.115;
uniform float uv_padding : hint_range(0.0, 0.45) = 0.14;
uniform float seed_phase = 0.0;

varying vec4 v_tint;

const int SHARD_COUNT = 6;

void vertex() {
    v_tint = COLOR;
}

vec2 rot2(vec2 v, float a) {
    float c = cos(a);
    float s = sin(a);
    return vec2(c * v.x - s * v.y, s * v.x + c * v.y);
}

vec2 get_base_seed(int i) {
    // 6 asymmetric seeds tuned so fracture lines crack jaggedly across the
    // die face without forming a symmetric pizza-slice starburst, while keeping
    // the numeral readable at HUD scale.
    if (i == 0) return vec2(0.45, 0.18);
    if (i == 1) return vec2(0.79, 0.30);
    if (i == 2) return vec2(0.80, 0.68);
    if (i == 3) return vec2(0.48, 0.83);
    if (i == 4) return vec2(0.22, 0.71);
    return vec2(0.19, 0.35);
}

vec2 get_seed(int i) {
    vec2 s = get_base_seed(i) - vec2(0.5);
    return vec2(0.5) + rot2(s, seed_phase);
}

float get_shard_spread_scale(int i) {
    if (i == 0) return 1.14;
    if (i == 1) return 0.90;
    if (i == 2) return 1.22;
    if (i == 3) return 1.00;
    if (i == 4) return 0.88;
    return 1.06;
}

float get_shard_rot_sign(int i) {
    if (i == 0) return -0.95;
    if (i == 1) return 0.80;
    if (i == 2) return -0.70;
    if (i == 3) return 1.00;
    if (i == 4) return -0.85;
    return 0.65;
}

vec4 sample_die_clamped(sampler2D tex, vec2 uv) {
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
        return vec4(0.0);
    }
    return texture(tex, uv);
}

// Exact Euclidean signed distance inside Voronoi cell `idx` (> 0 strictly inside).
float voronoi_cell_margin(vec2 p, int idx) {
    vec2 si = get_seed(idx);
    float best_other = 100.0;
    for (int j = 0; j < SHARD_COUNT; j++) {
        if (j == idx) {
            continue;
        }
        vec2 sj = get_seed(j);
        vec2 mid = 0.5 * (si + sj);
        vec2 dir = normalize(sj - si);
        float margin = dot(mid - p, dir);
        best_other = min(best_other, margin);
    }
    return best_other;
}

void fragment() {
    float span = max(1.0 - 2.0 * uv_padding, 0.001);
    vec2 die_uv = (UV - vec2(uv_padding)) / span;
    float amt = clamp(shatter_amount, 0.0, 1.0);

    if (amt <= 0.001) {
        vec4 intact = sample_die_clamped(TEXTURE, die_uv);
        COLOR = vec4(intact.rgb * tint_color.rgb, intact.a * tint_color.a) * v_tint;
    } else {
        vec2 crack_center = vec2(0.5) + rot2(vec2(-0.03, -0.04), seed_phase);
        float aa = max(0.006, length(fwidth(die_uv)) * 1.05);

        // Optional fissure backdrop (transparent by default so gaps show the real
        // tray or dark modal cleanly with zero muddy fill on light frame.png).
        vec3 out_rgb = crack_bg_color.rgb;
        float out_a = 0.0;
        if (crack_bg_color.a > 0.001) {
            vec4 orig_sample = sample_die_clamped(TEXTURE, die_uv);
            out_a = orig_sample.a * crack_bg_color.a * smoothstep(0.0, 0.25, amt) * (1.0 - 0.35 * amt);
        }

        float show_seam = smoothstep(0.02, 0.22, amt);
        float sw = max(seam_width, 0.001);

        // Test all 6 inverse-transformed shards to produce clean separated pieces.
        for (int i = 0; i < SHARD_COUNT; i++) {
            vec2 s_pos = get_seed(i);
            vec2 out_dir = normalize(s_pos - crack_center);
            vec2 shift = out_dir * (amt * max_spread * get_shard_spread_scale(i));
            float rot = amt * max_rotation * get_shard_rot_sign(i);

            vec2 local = die_uv - (s_pos + shift);
            vec2 p_orig = s_pos + rot2(local, -rot);

            float margin = voronoi_cell_margin(p_orig, i);
            float cell_mask = smoothstep(-aa * 0.5, aa * 0.5, margin);

            if (cell_mask > 0.001) {
                vec4 src = sample_die_clamped(TEXTURE, p_orig);
                float shard_a = src.a * cell_mask;
                if (shard_a > 0.001) {
                    vec3 shard_rgb = src.rgb * tint_color.rgb;

                    // Crisp dark outer bevel lip gives real thickness against light trays.
                    float edge_dark = (1.0 - smoothstep(0.0, sw * 1.45, margin)) * show_seam;
                    shard_rgb = mix(shard_rgb, shard_rgb * 0.45, edge_dark * 0.65);

                    // Coral-crimson glowing fracture face right along the cut edge.
                    float edge_seam = (1.0 - smoothstep(0.0, sw, margin)) * show_seam;
                    shard_rgb = mix(shard_rgb, seam_color.rgb, edge_seam * seam_color.a * 0.90);

                    // Subtle bright inner crack highlight on the very edge pixel.
                    float lip_hi = (1.0 - smoothstep(0.0, sw * 0.35, margin)) * show_seam;
                    shard_rgb += vec3(1.0, 0.72, 0.68) * lip_hi * 0.35;

                    float sa = shard_a * tint_color.a;
                    float ca = sa + out_a * (1.0 - sa);
                    out_rgb = ca > 0.0001
                        ? (clamp(shard_rgb, vec3(0.0), vec3(1.0)) * sa + out_rgb * out_a * (1.0 - sa)) / ca
                        : vec3(0.0);
                    out_a = ca;
                }
            }
        }

        COLOR = vec4(out_rgb, clamp(out_a, 0.0, 1.0)) * v_tint;
    }
}
