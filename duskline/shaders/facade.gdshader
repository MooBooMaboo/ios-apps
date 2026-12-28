shader_type spatial;
render_mode unshaded, fog_disabled;
#include "air.gdshaderinc"
#include "shadow.gdshaderinc"
// Windows, rooms, brick and steel are all drawn here, so a neighbourhood is one draw call.
// UV: window cells. UV2: cells across, 0 on street level. CUSTOM0: style, seed, sunlit-above, -. COLOR: wall tint.

global uniform float rooms;      // 0 = flat lit windows, for headsets that need the time back
varying vec2 cell;
varying vec3 wp;
varying vec3 wn;
varying flat vec4 fac;
varying flat vec2 dim;
varying flat vec3 tint;

void vertex() { cell = UV; dim = UV2; fac = CUSTOM0; tint = COLOR.rgb; wp = VERTEX; wn = round(NORMAL); }

vec3 lamp_color(float h) { return h < 0.72 ? vec3(1.0, 0.52, 0.20) : h < 0.88 ? vec3(1.0, 0.74, 0.46) : h < 0.95 ? vec3(0.50, 0.78, 0.86) : vec3(1.0, 0.34, 0.42); }

// A box room behind the glass, traced in window-cell space.
vec3 room(vec2 f, vec3 dir, vec3 lamp, float h) {
	vec3 p = vec3(f, 0.0);
	vec3 way = step(vec3(0.0), dir);
	vec3 t = (way - p) / ((way * 2.0 - 1.0) * max(abs(dir), vec3(1e-4)));
	float m = min(t.x, min(t.y, t.z));
	vec3 q = p + dir * m;
	vec3 wall = mix(vec3(0.62, 0.42, 0.30), vec3(0.30, 0.38, 0.44), fract(h * 7.3)) * (0.45 + 0.55 * q.y);
	if (m == t.z) wall *= 1.0 - 0.72 * step(q.y, 0.30 + 0.25 * fract(h * 31.0)) * step(fract(q.x * 1.7 + h * 5.0), 0.55);   // furniture
	else if (m == t.y) wall = dir.y > 0.0 ? vec3(0.7) + 3.0 * step(abs(q.x - 0.5), 0.22) * step(abs(q.z - 0.45), 0.1) : vec3(0.18, 0.12, 0.09);
	return wall * lamp * (1.25 - 0.7 * q.z);
}

void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD + mat3(INV_VIEW_MATRIX) * EYE_OFFSET;
	vec3 v = wp - cam; float dist = length(v); v /= dist;
	vec3 n = round(wn);
	float style = fac.x, seed = fac.y, sun_top = fac.z;
	bool wall_face = abs(n.y) < 0.5;
	vec2 w = max(fwidth(cell), vec2(1e-4));

	// Light: violet sky above, warm bounce from the street, sun on whatever stands clear of its neighbours.
	float open = mix(0.40, 1.0, smoothstep(0.0, max(sun_top, 20.0), wp.y));
	float facing = dot(n, sun_dir);
	float sunned = facing > 0.0 ? sun_reaches(wp, n) : 0.0;
	vec3 light = mix(amb_low, amb_high, 0.5 + 0.5 * n.y) * open;
	light += sun_col * max(facing, 0.0) * sunned;
	light += warm_col * (max(dot(n.xz, normalize(sun_dir.xz)), 0.0) + 0.36 * abs(n.x)) * open;
	light += vec3(1.0, 0.44, 0.15) * 0.46 * night.x * exp(-wp.y * 0.12) * (wall_face ? 1.0 : 0.3);
	vec3 base = tint;
	vec3 col;

	if (style > 3.5 || !wall_face) {
		float ww = max(w.x, w.y) * 1.5;
		if (style > 4.5 && wall_face) {
			float x = stripe(cell.x + cell.y, 0.0, 0.16, ww) + stripe(cell.x - cell.y, 0.0, 0.16, ww);
			base *= mix(0.35, 1.1, clamp(x, 0.0, 1.0));
		} else if (style > 4.5) {                                   // walkway: tread plate with lit edges
			float seam = max(stripe(cell.x, 0.0, 0.015, w.x), stripe(cell.y, 0.0, 0.015, w.y));
			vec2 q = cell * 14.0; float near = 1.0 - smoothstep(3.0, 14.0, dist);
			float tread = smoothstep(0.30, 0.18, length((fract(q) - 0.5) * (mod(floor(q.x) + floor(q.y), 2.0) > 0.5 ? vec2(1.0, 3.0) : vec2(3.0, 1.0))));
			base *= (1.0 - 0.6 * seam) * (1.0 + 0.55 * tread * near);
		} else if (!wall_face) {
			float near = 1.0 - smoothstep(20.0, 90.0, dist);
			base = mix(tint, vec3(0.24, 0.21, 0.26), 0.65) * (0.84 + 0.20 * vnoise(wp.xz * 0.7) + 0.12 * (hash12(floor(wp.xz * 6.0)) - 0.5) * near);
		}
		col = base * light;
	} else {
		vec2 id = floor(cell), f = fract(cell);
		bool shop = wp.y < 5.0 && dim.y < 0.5;
		vec4 r = style < 0.5 ? vec4(0.24, 0.76, 0.20, 0.80) : style < 1.5 ? vec4(0.03, 0.97, 0.34, 0.86) : style < 2.5 ? vec4(0.035, 0.965, 0.03, 0.97) : vec4(0.27, 0.73, 0.10, 0.90);
		if (shop) r = vec4(0.06, 0.94, 0.0, 0.86);
		float cx = stripe(cell.x, r.x, r.y, w.x), cy = stripe(cell.y, r.z, r.w, w.y);
		float corner = smoothstep(0.0, w.x + 0.01, cell.x - 0.12) * smoothstep(0.0, w.x + 0.01, dim.x - 0.12 - cell.x);
		float glass = cx * cy * corner;
		float near = 1.0 - smoothstep(25.0, 110.0, dist);
		float ledge = stripe(cell.y, r.w, min(r.w + 0.05, 1.0), w.y) * cx;                      // shadow under the lintel
		if (style < 0.5) {
			float mort = stripe(cell.y * 14.0, 0.0, 0.16, w.y * 14.0) * near;
			base *= 1.0 - 0.28 * mort;
			base *= 0.90 + 0.20 * hash12(floor(vec2(cell.x * 9.0 + mod(floor(cell.y * 14.0), 2.0) * 0.5, cell.y * 14.0))) * near;
			base *= 1.0 + 0.40 * stripe(cell.y, 0.13, 0.20, w.y) * cx;
		} else if (style < 1.5) {
			base *= 1.0 + 0.25 * stripe(cell.y, 0.26, 0.34, w.y) - 0.3 * stripe(cell.y, 0.0, 0.05, w.y);
			base *= 1.0 - 0.18 * stripe(cell.x * 0.5, 0.0, 0.01, w.x * 0.5) * near;
		} else if (style > 2.5) {
			base *= 1.0 + 0.25 * stripe(cell.x, 0.0, 0.2, w.x) - 0.35 * stripe(cell.x, 0.2, 0.27, w.x);
			base *= mix(1.0, 0.62, cx * (1.0 - cy));
		}
		base *= 0.92 + 0.16 * vnoise(vec2(cell.x * 0.35 + seed * 40.0, cell.y * 0.12));       // weathering
		col = base * light * (1.0 - 0.35 * ledge);

		float blur = smoothstep(0.45, 1.3, max(w.x, w.y));
		float h = hash12(id + floor(seed * 9173.0)), h2 = hash12(id.yx * 1.7 + floor(seed * 5557.0)), hf = hash12(vec2(id.y, floor(seed * 7331.0)));
		// Offices light whole runs of a floor, homes light one window at a time.
		float p = style < 0.5 || style > 2.5 ? 0.33 : hf < 0.26 ? 0.72 : 0.17;
		if (shop) p = 0.86;
		p *= night.y;
		float lit = mix(step(h, p), p, blur);
		vec3 lamp = mix(lamp_color(style < 0.5 || style > 2.5 ? h2 : fract(hf * 9.7 + step(0.9, h2) * 0.3)), vec3(0.98, 0.56, 0.27), blur);
		float level = mix(0.45 + 0.95 * fract(h2 * 13.0), 0.85, blur);

		vec3 inside = lamp * 0.80;
		if (dist < 75.0 * rooms && h < p && glass > 0.01) {
			vec3 t = vec3(-n.z, 0.0, n.x);
			if (abs(n.z) > 0.5) t = vec3(n.z, 0.0, 0.0); else t = vec3(0.0, 0.0, -n.x);
			vec2 cs = style < 0.5 ? vec2(3.1, 3.7) : style < 1.5 ? vec2(2.6, 3.9) : style < 2.5 ? vec2(1.9, 3.8) : vec2(2.5, 3.6);
			vec3 rd = vec3(dot(v, t) / cs.x, v.y / cs.y, -dot(v, n) / 4.5);
			inside = mix(room(f, rd, lamp, h2), inside, smoothstep(45.0, 75.0, dist));
		}
		float blind = step(0.62, fract(h2 * 23.0)) * step(1.0 - f.y, 0.14 + 0.5 * fract(h * 41.0)) * (1.0 - blur);
		inside = mix(inside, lamp * vec3(0.55, 0.46, 0.38) * (0.85 + 0.15 * stripe(f.y * 22.0, 0.0, 0.5, w.y * 22.0)), blind);

		vec3 rf = reflect(v, n);
		float fr = 0.12 + 0.75 * pow(1.0 - max(-dot(v, n), 0.0), 4.0);
		vec3 mirror = mix((amb_low * 0.30 + vec3(0.02, 0.008, 0.0) * night.x) * (0.6 + 0.8 * vnoise(rf.xz * 6.0 + id * 0.13)), sky_base(vec3(rf.x, abs(rf.y), rf.z)), smoothstep(-0.02, 0.30, rf.y + 0.22 * smoothstep(sun_top * 0.5, sun_top * 1.3, wp.y)));
		vec3 pane = mix(amb_high * mix(0.16, 0.07, night.x), mirror, 0.10 + fr + (style > 1.5 && style < 2.5 ? 0.20 : 0.0));
		pane += inside * lit * level * (shop ? 1.5 : 1.15) * mix(0.55, 1.0, night.x);
		pane += sun_col * sunned * pow(max(dot(rf, sun_dir), 0.0), 220.0) * 1.3;
		if (style < 0.5 || style > 2.5) pane *= 1.0 - 0.85 * stripe(cell.x, 0.485, 0.515, w.x) - (style < 0.5 ? 0.7 : 0.0) * stripe(cell.y, 0.50, 0.525, w.y);
		else pane *= 1.0 - 0.45 * stripe(cell.y, 0.60, 0.625, w.y);
		// Frame edge catches a little light
		float frame = clamp(stripe(cell.x, r.x, r.x + 0.025, w.x) + stripe(cell.x, r.y - 0.025, r.y, w.x), 0.0, 1.0) * cy + clamp(stripe(cell.y, r.z, r.z + 0.02, w.y), 0.0, 1.0) * cx;
		pane = mix(pane, base * light * 0.55, clamp(frame, 0.0, 1.0) * 0.8);
		col = mix(col, pane, glass);
	}
	ALBEDO = fogged(col, wp, cam) + (hash12(FRAGCOORD.xy) - 0.5) * 0.0035;
}
