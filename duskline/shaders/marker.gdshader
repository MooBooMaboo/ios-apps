shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, blend_mix, depth_test_disabled, depth_draw_never;
// Where the hand would hook: three ticks and a dot. Hollow when assist bends the shot.
uniform vec3 tint;
uniform float solid = 1.0;
uniform float turn = 0.0;
void vertex() {
	vec3 at = MODEL_MATRIX[3].xyz;
	float s = max(0.10, distance(at, CAMERA_POSITION_WORLD) * 0.017);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * s, INV_VIEW_MATRIX[1] * s, INV_VIEW_MATRIX[2] * s, vec4(at, 1.0));
}
void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p), aa = fwidth(r) * 1.2;
	float seg = abs(fract((atan(p.y, p.x) + turn) / 6.28318 * 3.0) - 0.5);
	float ring = smoothstep(0.62 - aa, 0.62, r) * smoothstep(0.86 + aa, 0.86, r) * smoothstep(0.31, 0.29, seg);
	float dot_ = smoothstep(0.15 + aa, 0.15, r);
	float dark = smoothstep(0.98, 0.80, r) * smoothstep(0.42, 0.62, r) * 0.25;
	float a = max(max(ring, dot_) * (0.6 + 0.4 * solid), dark);
	ALBEDO = mix(vec3(0.02, 0.01, 0.03), tint * (0.7 + 0.6 * solid), max(ring, dot_));
	ALPHA = a;
}
