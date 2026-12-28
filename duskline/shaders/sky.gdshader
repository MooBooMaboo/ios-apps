shader_type sky;
#include "air.gdshaderinc"
global uniform vec3 cloud_dark;
global uniform vec3 cloud_lit;

float fbm(vec2 p) { return vnoise(p) * 0.5 + vnoise(p * 2.1 + 7.0) * 0.27 + vnoise(p * 4.3 + 3.0) * 0.15 + vnoise(p * 8.7) * 0.08; }

void sky() {
	vec3 d = normalize(EYEDIR), c = sky_base(d);
	float s = max(dot(d, sun_dir), 0.0);
	c += halo_col * (pow(s, 24.0) * 0.45 + pow(s, 260.0) * 0.9);
	float disc = smoothstep(0.99945, 0.99965, s) * smoothstep(-0.005, 0.01, d.y);
	c = mix(c, disc_col, disc * min(1.0, disc_col.r * 4.0));
	if (d.y > 0.01) {
		// Long thin cloud streets.
		vec2 p = d.xz / (d.y + 0.16);
		float n = fbm(vec2(p.x * 0.9, p.y * 2.6));
		float m = smoothstep(0.50, 0.80, n) * smoothstep(0.01, 0.12, d.y) * (1.0 - smoothstep(0.40, 0.75, d.y));
		c = mix(c, mix(cloud_dark, cloud_lit, pow(s * 0.5 + 0.5, 6.0)), m * 0.55);
		if (night.z > 0.01) {
			vec2 g = d.xz / (1.0 + d.y) * 170.0, id = floor(g);
			float h = hash12(id);
			c += night.z * step(0.976, h) * smoothstep(0.26, 0.0, length(fract(g) - 0.5)) * mix(smoothstep(0.22, 0.65, d.y), smoothstep(0.05, 0.3, d.y), clamp(night.z - 0.6, 0.0, 1.0)) * (1.0 - m) * (0.25 + 0.6 * hash12(id + 9.0));
		}
	}
	COLOR = c;
}
