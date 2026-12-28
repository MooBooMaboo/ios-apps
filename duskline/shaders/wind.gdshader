shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, blend_add, depth_draw_never;
// Streaks of air. They exist only at speed and never cross the middle of the view.
uniform vec3 vel;
uniform float level;
varying float f;
void vertex() {
	const float S = 26.0;
	vec3 eye = CAMERA_POSITION_WORLD, w = eye + (fract(VERTEX - eye / S) - 0.5) * S, d = w - eye;
	vec3 dir = normalize(vel + vec3(1e-4));
	float r = length(d), off = length(d - dir * dot(d, dir));
	f = level * (1.0 - UV.y * 0.9) * smoothstep(3.0, 6.0, off) * (1.0 - smoothstep(9.0, 13.0, r));
	vec3 s = normalize(cross(dir, d + vec3(1e-4)));
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(w - vel * UV.y * 0.045 + s * UV.x * 0.007, 1.0));
}
void fragment() { ALBEDO = vec3(1.0, 0.82, 0.74) * f * 0.42; }
