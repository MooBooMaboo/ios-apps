shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;
#include "air.gdshaderinc"
// Gates and anchors: lit solids. COLOR.a carries each bar's place in the ripple.
uniform vec3 tint = vec3(1.0);
uniform float ripple = 0.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float k = 1.0 + ripple * (0.35 + 0.65 * pow(0.5 + 0.5 * sin(TIME * 5.0 - COLOR.a * 6.2831), 3.0));
	float edge = 0.72 + 0.28 * abs(dot(normalize(NORMAL), normalize(VIEW)));
	vec3 c = tint * k * edge;
	ALBEDO = mix(c, fogged(c, wp, CAMERA_POSITION_WORLD), 0.35);
}
