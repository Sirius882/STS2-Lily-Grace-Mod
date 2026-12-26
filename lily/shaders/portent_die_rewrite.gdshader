shader_type canvas_item;
render_mode unshaded;

// Lightweight rewrite-burst & cascade shimmer shader for Lily's Pre-Rolled Dice queue.
// Used for:
//   - Wish Option A per-die click burst (mode 0 = radiant gold 20, mode 1 = crimson-plum 1)
//   - Confirm cascade wave across all 10 dice (staggered progress 0 -> 1)
//   - Subtle manipulation ripples (mode 2 = pearl-violet / Creep Closer / White Bloom)
//   - Brief emerald-gold Garden in Heart bloom (mode 2 with emerald colors)
//
// Coordinate & Padding Convention:
//   Matches portent_die_glow.gdshader: uv_padding = 0.26 => quad_size = die_size / 0.48.

uniform vec4 primary_color : source_color = vec4(1.0, 0.84, 0.34, 1.0);
uniform vec4 secondary_color : source_color = vec4(1.0, 0.97, 0.82, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float uv_padding : hint_range(0.0, 0.45) = 0.26;
uniform float ring_strength : hint_range(0.0, 2.0) = 1.0;
uniform float sheen_strength : hint_range(0.0, 2.0) = 1.0;
uniform float star_strength : hint_range(0.0, 2.0) = 0.85;
uniform int mode = 0;

varying vec4 v_tint;

void vertex() {
    v_tint = COLOR;
}

vec4 sample_die_clamped(sampler2D tex, vec2 uv) {
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
        return vec4(0.0);
    }
    return texture(tex, uv);
}

void fragment() {
    float p = clamp(progress, 0.0, 1.0);
    if (p <= 0.001 || p >= 0.999) {
        COLOR = vec4(0.0);
    } else {
        float span = max(1.0 - 2.0 * uv_padding, 0.001);
        vec2 die_uv = (UV - vec2(uv_padding)) / span;
        vec2 centered = die_uv - vec2(0.5);
        float dist = length(centered);
        float src_a = sample_die_clamped(TEXTURE, die_uv).a;

        // Smooth fade envelope (fast punch-in, graceful tail out).
        float fade_in = smoothstep(0.0, 0.09, p);
        float fade_out = 1.0 - smoothstep(0.18, 1.0, p);
        float env = fade_in * fade_out;

        // 1. Expanding radial shockwave ring (stays strictly inside padded quad bounds).
        float ease_out = 1.0 - pow(max(1.0 - p, 0.0), 2.4);
        float ring_r = mix(0.32, 0.86, ease_out);
        float ring_w = mix(0.13, 0.055, ease_out);
        float ring_u = (dist - ring_r) / max(ring_w, 0.01);
        float ring = exp(-(ring_u * ring_u));
        // Softly attenuate ring near outer padded edge so it never clips into a square.
        float outer_guard = 1.0 - smoothstep(0.76, 0.98, dist);
        // Let the ring sit cleanly around and just outside the die silhouette.
        float ring_a = ring * outer_guard * (1.0 - p * 0.88) * fade_in * ring_strength * 0.72;

        // Subtle soft aura burst directly hugging the silhouette.
        float halo_u = max(dist - 0.34, 0.0) / 0.24;
        float halo = exp(-(halo_u * halo_u)) * outer_guard;
        float halo_a = halo * (1.0 - p) * fade_in * 0.36;

        // 2. Diagonal specular fate sheen sweeping across the die face itself.
        float diag = (die_uv.x * 0.78 - die_uv.y * 0.62);
        float sweep_pos = mix(-0.85, 0.95, ease_out);
        float sheen_u = (diag - sweep_pos) / 0.19;
        float sheen_band = exp(-(sheen_u * sheen_u));
        float flash_wash = (1.0 - smoothstep(0.0, 0.42, p)) * 0.32;
        float face_a = src_a * (sheen_band * 0.82 * sheen_strength + flash_wash) * env;

        // 3. Delicate crest sparkle (4-point star for high-fate 20, subtle twin pulse for low-fate 1).
        float star_a = 0.0;
        if (star_strength > 0.01) {
            vec2 sp = mode == 1 ? (die_uv - vec2(0.5, 0.5)) : (die_uv - vec2(0.72, 0.24));
            float sd = length(sp);
            if (mode == 0) {
                float sx = exp(-abs(sp.y) * 30.0) * exp(-abs(sp.x) * 6.5);
                float sy = exp(-abs(sp.x) * 30.0) * exp(-abs(sp.y) * 6.5);
                float core = exp(-sd * 14.0);
                float star_env = smoothstep(0.04, 0.20, p) * (1.0 - smoothstep(0.26, 0.85, p));
                star_a = clamp(sx * 0.8 + sy * 0.8 + core * 1.1, 0.0, 1.0) * star_env * star_strength * 0.9;
            } else if (mode == 1) {
                // Inward plum-crimson ripple cross accent.
                float r2 = mix(0.60, 0.26, ease_out);
                float inner_u = (dist - r2) / 0.06;
                float inner_ring = exp(-(inner_u * inner_u)) * src_a;
                star_a = inner_ring * env * star_strength * 0.55;
            }
        }

        // Composite color: primary body + secondary crest highlights.
        float total_a = clamp(max(max(ring_a + halo_a, face_a), star_a), 0.0, 1.0);
        vec3 col = mix(primary_color.rgb, secondary_color.rgb, clamp(face_a * 0.75 + star_a * 0.95 + ring * 0.35, 0.0, 1.0));
        COLOR = vec4(col, total_a) * v_tint;
    }
}
