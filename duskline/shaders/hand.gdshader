shader_type spatial;
render_mode unshaded, fog_disabled;
#include "air.gdshaderinc"
// Gloves: baked detail under the same light as the city. Sun, sky, street bounce and a sky reflection.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic;   // a = lit parts
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic;                     // occlusion, roughness, metal
uniform sampler2D normal_tex : filter_linear_mipmap_anisotropic;
uniform vec3 accent = vec3(0.2, 1.0, 0.68);
uniform float glow = 1.0;
uniform float gauge = -1.0;        // winch only: line tension 0..1
global uniform float sunlit;       // 1 = the sun reaches you
global uniform float street;       // 1 = down among the lamps

varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec4 a = texture(albedo_tex, UV);
	vec3 orm = texture(orm_tex, UV).rgb;
	vec2 t = texture(normal_tex, UV).rg * 2.0 - 1.0;
	vec3 n = normalize(TANGENT * t.x + BINORMAL * t.y + NORMAL * sqrt(max(1.0 - dot(t, t), 0.02)));
	n = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz);
	vec3 v = normalize(CAMERA_POSITION_WORLD - wp);
	float ao = orm.r, rough = orm.g, metal = orm.b;
	float nv = max(dot(n, v), 0.03);
	vec3 f0 = mix(vec3(0.045), a.rgb, metal);
	vec3 fres = f0 + (max(vec3(1.0 - rough), f0) - f0) * pow(1.0 - nv, 5.0);

	vec3 amb = mix(amb_low * 1.6, amb_high * 1.35, 0.5 + 0.5 * n.y) * mix(0.55, 1.0, min(night.x, 1.0));
	amb += warm_col * 1.3 * max(dot(n.xz, normalize(sun_dir.xz)) * 0.85 + 0.15, 0.0) + vec3(1.0, 0.52, 0.22) * street * night.x * (0.35 - 0.25 * n.y);
	vec3 col = a.rgb * (1.0 - metal) * amb * ao;
	vec3 r = reflect(-v, n);
	vec3 env = mix(sky_base(vec3(r.x, abs(r.y), r.z)) * 1.25 + amb_high * 0.12, amb * 0.42, clamp(rough * 1.25, 0.0, 1.0));
	env *= mix(0.35, 1.0, smoothstep(-0.5, 0.25, r.y));
	col += env * fres * ao;

	// Sun, and a soft key from over your shoulder so the gloves never go flat.
	float al = rough * rough;
	for (int i = 0; i < 2; i++) {
		vec3 l = i == 0 ? sun_dir : normalize(vec3(-0.45, 0.80, 0.50));
		vec3 c = i == 0 ? sun_col * 1.7 * sunlit : amb_high * mix(0.55, 1.35, min(night.x, 1.0));
		vec3 h = normalize(l + v);
		float nl = max(dot(n, l), 0.0), nh = max(dot(n, h), 0.0), d = nh * nh * (al * al - 1.0) + 1.0;
		float spec = al * al / (d * d) * 0.25 / max(mix(nl * nv, 1.0, al * 0.5), 0.05);
		col += c * nl * (a.rgb * (1.0 - metal) + f0 * min(spec, 12.0)) * mix(ao, 1.0, 0.35);
	}
	vec3 lamp = accent * glow;
	if (gauge >= 0.0) lamp = mix(lamp, vec3(1.0, 0.75, 0.35) * 2.0, smoothstep(0.55, 1.0, gauge));
	col = mix(col, lamp + 0.25 * glow * dot(accent, vec3(0.33)), a.a);
	ALBEDO = col;
}
