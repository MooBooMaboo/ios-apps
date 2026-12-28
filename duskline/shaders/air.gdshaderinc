// One sky for everything: background, fog, window reflections, water and gloves all read these.
// Daylight.gd sets them. All colours are linear.
global uniform vec3 sun_dir;        // towards the sun, or the moon
global uniform vec3 sun_col;        // its light on a wall
global uniform vec3 disc_col;
global uniform vec3 halo_col;       // glow round the disc
global uniform vec3 far_col;        // horizon away from the sun
global uniform vec3 near_col;       // horizon under the sun
global uniform vec3 mid_far;
global uniform vec3 mid_near;
global uniform vec3 top_col;
global uniform vec3 amb_low;        // light from the street side
global uniform vec3 amb_high;       // light from the sky side
global uniform vec3 warm_col;       // spill from the bright horizon
global uniform vec4 night;          // lamps, share of windows lit, stars, haze

float hash12(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), f.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + 1.0), f.x), f.y);
}
vec3 sky_base(vec3 d) {
	float y = max(d.y, 0.0);
	float s = dot(normalize(vec3(d.x, 0.0, d.z) + 1e-5), normalize(vec3(sun_dir.x, 0.0, sun_dir.z))) * 0.5 + 0.5;
	vec3 c = mix(mix(far_col, near_col, s * s * s), mix(mid_far, mid_near, s * s), smoothstep(0.0, 0.17, y));
	return mix(c, top_col, smoothstep(0.07, 0.62, y));
}
vec3 fogged(vec3 col, vec3 wp, vec3 cam) {
	vec3 v = wp - cam; float dist = length(v); v /= max(dist, 1e-3);
	float low = exp(-max(wp.y, 0.0) * 0.014);
	float f = 1.0 - exp(-pow(dist * (0.00080 + 0.00085 * low) * night.w, 1.25));
	return mix(col, sky_base(vec3(v.x, max(v.y, 0.0) * 0.6, v.z)) * 0.80, clamp(f, 0.0, 1.0));
}
// Exact box filter of a repeating [a,b] stripe: crisp close up, no shimmer far away.
float stripe(float x, float a, float b, float w) {
	float lo = x - w * 0.5, hi = x + w * 0.5, k = b - a;
	return clamp(((floor(hi) - floor(lo)) * k + clamp(fract(hi) - a, 0.0, k) - clamp(fract(lo) - a, 0.0, k)) / w, 0.0, 1.0);
}
