shader_type canvas_item;
render_mode unshaded;

// Renders one intent-consumption rounded rectangle band (l1 -> l2) positioned
// ABOVE the queue tray frame and BELOW the queue dice.
//   - Top/bottom corner radius = corner_radius_ratio * band_height_px (default 10%).
//   - Horizontal alpha gradient: alpha_left (0.70) at UV.x = 0 (l1)
//     to alpha_right (0.00) at UV.x = 1 (l2).
//   - Normal-distribution sweep illumination f(x) centered at sweep_x_px:
//     peaks at +sweep_peak (+10%) at x = sweep_x_px and hits exact 0.0 at
//     |x - sweep_x_px| >= die_step_px (windowed 3-sigma Gaussian).
//
// Coordinate Convention:
//   Set band_left_px, band_width_px, band_height_px, sweep_x_px, and die_step_px
//   in the SAME parent/HUD visual pixel space (e.g. relative to the queue tray).

uniform vec4 band_color : source_color = vec4(0.90, 0.49, 0.40, 1.0);
uniform float alpha_left : hint_range(0.0, 1.0) = 0.70;
uniform float alpha_right : hint_range(0.0, 1.0) = 0.00;
uniform float corner_radius_ratio : hint_range(0.0, 0.5) = 0.10;
uniform float band_left_px = 0.0;
uniform float band_width_px = 120.0;
uniform float band_height_px = 88.0;
uniform float sweep_x_px = -120.0;
uniform float die_step_px = 60.0;
uniform float sweep_peak : hint_range(0.0, 1.0) = 0.10;
uniform float edge_softness_px : hint_range(0.2, 4.0) = 1.0;

varying vec4 v_tint;

void vertex() {
    v_tint = COLOR;
}

float sd_rounded_box(vec2 p, vec2 half_size, float r) {
    vec2 q = abs(p) - half_size + vec2(r);
    return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

// Windowed 3-sigma normal distribution: f(0) = 1.0, f(u >= 1.0) = 0.0 exactly.
float normal_window(float u) {
    if (u >= 1.0) {
        return 0.0;
    }
    const float k = 4.5; // 0.5 / (1/3)^2
    float g = exp(-k * u * u);
    float g_edge = exp(-k);
    return max(0.0, (g - g_edge) / (1.0 - g_edge));
}

void fragment() {
    vec2 size_px = vec2(max(band_width_px, 1.0), max(band_height_px, 1.0));
    vec2 p = (UV - vec2(0.5)) * size_px;
    float r = clamp(size_px.y * corner_radius_ratio, 0.0, min(size_px.x, size_px.y) * 0.5);

    float d = sd_rounded_box(p, size_px * 0.5, r);
    float aa = max(edge_softness_px, 0.5);
    float rect_mask = 1.0 - smoothstep(-aa * 0.5, aa * 0.5, d);

    float t = clamp(UV.x, 0.0, 1.0);
    float grad_alpha = mix(alpha_left, alpha_right, t);

    float x_px = band_left_px + t * size_px.x;
    float u = abs(x_px - sweep_x_px) / max(die_step_px, 0.001);
    float boost = sweep_peak * normal_window(u);

    // Smoothly brighten the band color by f(x) while preserving l2's fade to 0 alpha.
    vec3 lit_rgb = clamp(band_color.rgb * (1.0 + boost * 1.4) + vec3(boost * 0.65), vec3(0.0), vec3(1.0));
    float final_a = clamp(rect_mask * band_color.a * grad_alpha * (1.0 + boost), 0.0, 1.0);

    COLOR = vec4(lit_rgb, final_a) * v_tint;
}
