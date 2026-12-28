// The shadow map stores, for every square metre of the island, the height above which the sun is
// visible. One lookup gives real shadows on streets, roofs and walls alike.
uniform sampler2D shadow_map : filter_linear, repeat_disable;
const vec2 ISLE = vec2(912.0, 1072.0);
const float SHADOW_TOP = 300.0;
float sun_reaches(vec3 p, vec3 n) {
	vec2 uv = (p.xz + n.xz * 1.4) / ISLE + 0.5;
	float soft = 0.8 + 2.5 * clamp(1.0 - sun_dir.y * 1.6, 0.0, 1.0);
	float open = smoothstep(-soft * 0.4, soft, p.y + 0.3 - texture(shadow_map, uv).r * SHADOW_TOP);
	return uv == clamp(uv, 0.0, 1.0) ? open : 1.0;
}
