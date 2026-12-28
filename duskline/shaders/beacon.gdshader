shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled;
global uniform vec4 night;
varying float a;
void vertex() {
	vec3 at = MODEL_MATRIX[3].xyz;
	a = 0.25 + 0.75 * smoothstep(0.5, 1.0, sin(TIME * 2.4 + at.x));
	float s = max(1.0, distance(at, CAMERA_POSITION_WORLD) * 0.006);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * s, INV_VIEW_MATRIX[1] * s, INV_VIEW_MATRIX[2] * s, vec4(at, 1.0));
}
void fragment() { float d = length(UV - 0.5) * 2.0; ALBEDO = vec3(1.0, 0.10, 0.12) * a * pow(max(1.0 - d, 0.0), 2.0) * (0.5 + 2.0 * night.x); }
