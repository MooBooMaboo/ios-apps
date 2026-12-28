shader_type canvas_item;
render_mode blend_disabled, unshaded;
// Marches from each spot on the island towards the sun over a height map.
uniform sampler2D heights : filter_linear, repeat_disable;
uniform vec3 toward;
const vec2 ISLE = vec2(912.0, 1072.0);
const float SHADOW_TOP = 300.0;
void fragment() {
	float flat_ = max(length(toward.xz), 0.02), rise = max(toward.y, 0.02) / flat_;
	vec2 dir = toward.xz / flat_ / ISLE;
	float reach = min(1100.0, SHADOW_TOP / rise), stride = reach / 96.0, best = 0.0, s = min(1.6, stride);
	for (int i = 0; i < 96; i++) {
		vec2 q = UV + dir * s;
		if (q == clamp(q, 0.0, 1.0)) best = max(best, texture(heights, q).r * SHADOW_TOP - s * rise);
		s += stride;
	}
	COLOR = vec4(vec3(best / SHADOW_TOP), 1.0);
}
