shader_type spatial;
render_mode unshaded, fog_disabled;
#include "air.gdshaderinc"
#include "shadow.gdshaderinc"
// Lit-and-fogged props tinted by vertex colour; vertex alpha below 0.5 means it glows.
varying vec3 wp;
varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize(MODEL_NORMAL_MATRIX * NORMAL); }
void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD, n = normalize(wn);
	vec3 light = mix(amb_low, amb_high, 0.5 + 0.5 * n.y) + sun_col * max(dot(n, sun_dir), 0.0) * sun_reaches(wp, vec3(0.0)) + vec3(1.0, 0.43, 0.15) * 0.42 * night.x * exp(-wp.y * 0.12);
	ALBEDO = fogged(COLOR.a < 0.5 ? COLOR.rgb * mix(0.5, 3.2, night.x) : COLOR.rgb * light, wp, cam);
}
