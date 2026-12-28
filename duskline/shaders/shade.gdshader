shader_type spatial;
render_mode unshaded, fog_disabled, cull_front, blend_mix, depth_test_disabled, depth_draw_never;
// Comfort vignette and fades, on a shell round the head.
uniform float narrow = 0.0;
uniform float fade = 0.0;
varying vec3 d;
void vertex() { d = VERTEX; }
void fragment() {
	float ang = acos(clamp(-normalize(d).z, -1.0, 1.0)), e = mix(1.35, 0.52, narrow);
	ALBEDO = vec3(0.012, 0.007, 0.022);
	ALPHA = max(smoothstep(e, e + 0.22, ang) * min(1.0, narrow * 4.0), fade);
}
