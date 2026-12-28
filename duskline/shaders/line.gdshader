shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;
#include "air.gdshaderinc"
// Braided line: a strip that turns to face you, bent through points the game supplies.
const int N = 72;
uniform vec3 pts[72];
uniform vec3 accent;
uniform float load;
uniform float len = 1.0;
varying vec3 wp;
varying vec2 uv;
void vertex() {
	int i = int(UV.y + 0.5);
	vec3 p = pts[i], t = pts[min(i + 1, N - 1)] - pts[max(i - 1, 0)];
	vec3 v = p - CAMERA_POSITION_WORLD;
	float d = length(v);
	vec3 s = normalize(cross(t + vec3(1e-6, 0.0, 0.0), v / max(d, 1e-4)) + 1e-6);
	wp = p + s * UV.x * max(0.0021, d * 0.00075);
	uv = vec2(UV.x, UV2.x);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(wp, 1.0));
}
void fragment() {
	float d = distance(wp, CAMERA_POSITION_WORLD), core = sqrt(max(1.0 - uv.x * uv.x, 0.0));
	float s = uv.y * len, near = 1.0 - smoothstep(0.8, 5.0, d);
	float a = sin(s * 900.0 + uv.x * 2.6), b = sin(s * 900.0 - uv.x * 2.6 + 1.6);
	vec3 fibre = mix(vec3(0.26, 0.20, 0.27), vec3(0.98, 0.86, 0.78), core);
	fibre *= mix(1.0, 0.62 + 0.38 * smoothstep(-0.2, 0.7, max(a, b)), near);
	fibre = mix(fibre, accent, step(0.72, sin(s * 225.0 + uv.x * 1.3)) * 0.55 * near);          // tracer thread
	float pulse = smoothstep(0.90, 1.0, sin(s * 0.9 + TIME * 22.0)) * load;
	fibre += accent * (0.10 + 0.55 * load * core + pulse * 0.9);
	ALBEDO = fogged(fibre, wp, CAMERA_POSITION_WORLD);
}
