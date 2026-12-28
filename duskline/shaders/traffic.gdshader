shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;
#include "air.gdshaderinc"
#include "shadow.gdshaderinc"
// Cars move entirely in the vertex shader. INSTANCE_CUSTOM: lane position, axis, direction, random.
varying vec3 wp;
varying vec3 wn;
varying flat vec4 paint;
void vertex() {
	vec4 lane = INSTANCE_CUSTOM;
	float len = lane.y > 0.5 ? 900.0 : 1060.0;
	float s = mod(lane.w * len * 7.3 + TIME * (9.0 + 5.0 * fract(lane.w * 37.0)), len) - len * 0.5;
	vec3 p = VERTEX, n = NORMAL;
	if (lane.z > 0.0) { p.xz = -p.xz; n.xz = -n.xz; }
	if (lane.y > 0.5) { wp = vec3(s * lane.z + p.z, p.y, lane.x + p.x); wn = n.zyx; } else { wp = vec3(lane.x + p.x, p.y, s * lane.z + p.z); wn = n; }
	paint = COLOR;
	if (COLOR.r > 0.99 && COLOR.g > 0.99 && COLOR.a > 0.5) { float h = fract(lane.w * 11.0); paint.rgb = h < 0.3 ? vec3(0.42, 0.07, 0.10) : h < 0.7 ? vec3(0.07, 0.08, 0.16) : vec3(0.40, 0.36, 0.33); }
	VERTEX = wp;
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(wp, 1.0));
}
void fragment() {
	vec3 n = normalize(wn), cam = CAMERA_POSITION_WORLD;
	vec3 light = mix(amb_low, amb_high, 0.5 + 0.5 * n.y) * 0.85 + sun_col * max(dot(n, sun_dir), 0.0) * sun_reaches(wp, vec3(0.0)) + vec3(1.0, 0.43, 0.15) * 0.30 * night.x;
	vec3 r = reflect(normalize(wp - cam), n);
	vec3 body = paint.rgb * light + sky_base(vec3(r.x, abs(r.y), r.z)) * (0.07 + 0.14 * max(n.y, 0.0));
	ALBEDO = fogged(paint.a < 0.5 ? paint.rgb * mix(1.0, 4.0, night.x) : body, wp, cam);
}
