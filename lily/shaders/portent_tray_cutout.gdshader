shader_type canvas_item;
render_mode unshaded;

// Punches a crisp anti-aliased cutout matching the EXACT top-down silhouette
// of the tray die texture (e.g. d20_00.png) into the queue tray (frame.png),
// completely immune to NinePatchRect UV distortion.
//
// Coordinate Space Convention:
//   Uses `varying vec2 v_local_pos` captured from `VERTEX` in node-local pixels.
//   If applied to a NinePatchRect scaled by Vector2.One / 3f (like LilyQueueFrame):
//     - Set coord_scale = 3.0 and pass cutout_center_px / cutout_size_px in
//       VISUAL HUD pixels (relative to the tray's top-left corner), OR
//     - Keep coord_scale = 1.0 and pass unscaled NinePatchRect local pixels.
//   Assign `res://lily/images/ui/combat/portent/d20_00.png` to cutout_mask_tex.
//   For a 54x54 queue die icon, cutout_size_px = vec2(45.0, 45.0) (~83% scale)
//   punches a slot slightly smaller than the die with exact silhouette fidelity.

uniform bool cutout_enabled = false;
uniform sampler2D cutout_mask_tex : hint_default_transparent, filter_linear, repeat_disable;
uniform vec2 cutout_center_px = vec2(52.0, 54.0);
uniform vec2 cutout_size_px = vec2(45.0, 45.0);
uniform float cutout_alpha : hint_range(0.0, 1.0) = 0.22;
uniform float coord_scale : hint_range(0.1, 10.0) = 1.0;
uniform float rim_width_px : hint_range(0.0, 4.0) = 1.4;
uniform float rim_strength : hint_range(0.0, 0.6) = 0.18;
uniform vec4 rim_color : source_color = vec4(0.32, 0.26, 0.44, 1.0);

varying vec2 v_local_pos;

void vertex() {
    v_local_pos = VERTEX;
}

float sample_mask_alpha(vec2 uv) {
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
        return 0.0;
    }
    return texture(cutout_mask_tex, uv).a;
}

void fragment() {
    vec4 base = COLOR;
    if (cutout_enabled && cutout_size_px.x > 1.0 && cutout_size_px.y > 1.0) {
        vec2 p = v_local_pos / max(coord_scale, 0.0001);
        vec2 mask_uv = (p - cutout_center_px) / cutout_size_px + vec2(0.5);

        float raw_a = sample_mask_alpha(mask_uv);
        // Clean alpha edge matching the exact top-down d20 silhouette (including outer facets).
        float inside_mask = smoothstep(0.18, 0.72, raw_a);

        // Optional subtle outer bevel rim around the punched silhouette notch.
        if (rim_strength > 0.001 && rim_width_px > 0.01) {
            vec2 step_uv = vec2(rim_width_px) / cutout_size_px;
            float n = sample_mask_alpha(mask_uv + vec2(0.0, -step_uv.y));
            float s = sample_mask_alpha(mask_uv + vec2(0.0, step_uv.y));
            float e = sample_mask_alpha(mask_uv + vec2(step_uv.x, 0.0));
            float w = sample_mask_alpha(mask_uv + vec2(-step_uv.x, 0.0));
            float ne = sample_mask_alpha(mask_uv + vec2(step_uv.x, -step_uv.y) * 0.7071);
            float nw = sample_mask_alpha(mask_uv + vec2(-step_uv.x, -step_uv.y) * 0.7071);
            float se = sample_mask_alpha(mask_uv + vec2(step_uv.x, step_uv.y) * 0.7071);
            float sw = sample_mask_alpha(mask_uv + vec2(-step_uv.x, step_uv.y) * 0.7071);
            float dilate = max(max(max(n, s), max(e, w)), max(max(ne, nw), max(se, sw)));
            float rim = clamp(smoothstep(0.18, 0.72, dilate) - inside_mask * 0.85, 0.0, 1.0);
            base.rgb = mix(base.rgb, rim_color.rgb, rim * rim_strength);
        }

        base.a *= mix(1.0, cutout_alpha, inside_mask);
    }
    COLOR = base;
}
