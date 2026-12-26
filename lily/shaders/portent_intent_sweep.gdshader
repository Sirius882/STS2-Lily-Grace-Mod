shader_type canvas_item;
render_mode unshaded, blend_add;

// Renders the l3 vertical light-band sweeping ABOVE the queue dice, strictly
// clipped to one intent-consumption rounded rectangle (identical SDF mask to
// portent_intent_band.gdshader) so uncovered dice/areas show zero sweep glow.
//   - Peak brightness +sweep_peak (+10%) centered at x = sweep_x_px.
//   - Hits exact 0.0 at |x - sweep_x_px| >= die_step_px (windowed 3-sigma Gaussian).
//   - Top/bottom corner radius = corner_radius_ratio * band_height_px (default 10%).
//
// Coordinate Convention:
//   Create one ColorRect per IntentSpan sized/positioned identically to its
//   portent_intent_band.gdshader rect. Set band_left_px, band_width_px,
//   band_height_px, sweep_x_px, and die_step_px in the SAME tray/HUD visual
//   pixel space used by portent_intent_band.gdshader.

uniform vec4 sweep_color : source_color = vec4(1.0, 0.97, 0.92, 1.0);
uniform float corner_radius_ratio : hint_range(0.0, 0.5) = 0.10;
uniform float band_left_px = 0.0;
uniform float band_width_px = 120.0;
uniform float band_height_px = 88.0;
uniform float sweep_x_px = -120.0;
uniform float die_step_px = 60.0;
uniform float sweep_peak : hint_range(0.0, 1.0) = 0.10;
uniform float edge_softness_px : hint_range(0.2, 4.0) = 1.0;
uniform bool enabled = true;

varying vec4 v_tint;

void vertex() {
    v_tint = COLOR;
}

float sd_rounded_box(vec2 p, vec2 half_size, float r) {
    vec2 q = abs(p) - half_size + vec2(r);
    return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

// Identical windowed 3-sigma normal distribution to portent_intent_band.gdshader:
// f(0) = 1.0, f(u >= 1.0) = 0.0 exactly.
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
    float x_px = band_left_px + t * size_px.x;
    float u = abs(x_px - sweep_x_px) / max(die_step_px, 0.001);
    float fx = normal_window(u);

    float a = (enabled ? 1.0 : 0.0) * rect_mask * sweep_peak * fx * sweep_color.a * v_tint.a;
    COLOR = vec4(sweep_color.rgb * v_tint.rgb, clamp(a, 0.0, 1.0));
}
