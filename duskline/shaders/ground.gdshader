shader_type spatial;
render_mode unshaded, fog_disabled;
#include "air.gdshaderinc"
#include "shadow.gdshaderinc"
// Streets, pavements, parks and sea, drawn from world position alone.
const vec2 PITCH = vec2(88.0, 104.0);
const vec2 ROAD = vec2(8.0, 5.5);      // half road widths
const float LAMP0 = 516.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
float mark(float x, float hw, float w) { return clamp((hw + w * 0.5 - abs(x)) / w, 0.0, 1.0); }

void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD + mat3(INV_VIEW_MATRIX) * EYE_OFFSET;
	vec3 v = wp - cam; float dist = length(v); v /= dist;
	vec3 col;
	if (wp.y < -1.0) {
		float calm = 1.0 / (1.0 + dist * 0.006);
		vec2 p = wp.xz * 0.22;
		vec2 g = vec2(vnoise(p + TIME * 0.35) - vnoise(p * 1.3 - TIME * 0.3 + 5.0), vnoise(p.yx * 1.1 + TIME * 0.28 + 9.0) - vnoise(p.yx - TIME * 0.33)) * calm;
		vec3 n = normalize(vec3(g.x * 0.5, 1.0, g.y * 0.5)), r = reflect(v, n); r.y = abs(r.y);
		col = mix(amb_high * vec3(0.022, 0.030, 0.052), sky_base(r), 0.06 + 0.9 * pow(1.0 - max(-dot(v, n), 0.0), 4.0));
		col += sun_col * pow(max(dot(r, sun_dir), 0.0), 90.0) * 1.7;
	} else {
		vec2 q = wp.xz / PITCH, a = (fract(q + 0.5) - 0.5) * PITCH;          // metres from the nearest street centres
		vec2 w = max(fwidth(wp.xz), vec2(1e-3));
		bool rx = abs(a.x) < ROAD.x, rz = abs(a.y) < ROAD.y, road = rx || rz;
		float far = smoothstep(30.0, 120.0, dist);
		float grain = mix(vnoise(wp.xz * 1.6) * 0.6 + vnoise(wp.xz * 7.0) * 0.4, 0.5, far);
		vec3 base;
		if (road) {
			base = vec3(0.105, 0.090, 0.120) * (0.70 + 0.6 * grain);
			base *= 1.0 - 0.35 * smoothstep(0.62, 0.70, vnoise(wp.xz * 0.16)) * (1.0 - far);           // patched tarmac
			float paint = 0.0;
			if (rx && !rz) {
				float c = abs(a.y) - ROAD.y - 2.6;
				paint = max(mark(abs(a.x) - 0.22, 0.07, w.x), mark(abs(a.x) - 4.0, 0.07, w.x) * step(0.5, fract(wp.z / 9.0)));
				if (abs(c) < 1.6) paint = step(0.5, fract(a.x / 1.25)) * mark(c, 1.5, w.y);
				paint = max(paint, mark(abs(a.y) - ROAD.y - 5.4, 0.2, w.y));
			} else if (rz && !rx) {
				float c = abs(a.x) - ROAD.x - 2.6;
				paint = mark(a.y, 0.08, w.y) * step(0.5, fract(wp.x / 9.0));
				if (abs(c) < 1.6) paint = step(0.5, fract(a.y / 1.25)) * mark(c, 1.5, w.x);
			}
			base = mix(base, vec3(0.52, 0.44, 0.42), paint * 0.75 * (0.6 + 0.4 * grain));
		} else {
			vec2 s = abs(fract(wp.xz / 1.8) - 0.5);
			base = vec3(0.185, 0.145, 0.165) * (0.75 + 0.4 * grain) * (1.0 - 0.3 * step(0.47, max(s.x, s.y)) * (1.0 - smoothstep(20.0, 60.0, dist)));
			vec2 b = floor(q);
			if (b == vec2(2.0, 1.0) || b == vec2(-3.0, -3.0)) base = mix(vec3(0.040, 0.066, 0.034), vec3(0.075, 0.085, 0.036), grain);
		}
		// Lamp pools line the avenues.
		float lz = (fract((wp.z + LAMP0) / 26.0 + 0.5) - 0.5) * 26.0, lx = abs(a.x) - 8.4;
		vec3 light = mix(amb_low, amb_high, 0.75) * 0.82 + vec3(1.0, 0.56, 0.30) * 0.10 * night.x;
		light += sun_col * max(sun_dir.y, 0.0) * sun_reaches(wp, vec3(0.0)) * 0.75;
		light += night.x * vec3(1.45, 0.86, 0.44) * exp(-(lx * lx + lz * lz) * 0.026) * 1.25;
		col = base * light * 1.5;
		if (road) {                                                            // damp: holds sky and lamplight at low angles
			vec3 r = reflect(v, vec3(0.0, 1.0, 0.0));
			float wet = smoothstep(0.35, 0.75, vnoise(wp.xz * 0.11 + 3.0));
			col = mix(col, sky_base(r) * 0.9, pow(1.0 - max(-v.y, 0.0), 5.0) * (0.30 + 0.45 * wet) * (0.6 + 0.5 * grain));
		}
	}
	ALBEDO = fogged(col, wp, cam) + (hash12(FRAGCOORD.xy) - 0.5) * 0.0035;
}
