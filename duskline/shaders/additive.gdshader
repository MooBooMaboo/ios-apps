shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, blend_add, depth_draw_never;
uniform vec3 tint = vec3(1.0);
uniform float level = 1.0;
uniform float fall = 0.0;          // fades with height
varying float h;
void vertex() { h = VERTEX.y; }
void fragment() { ALBEDO = tint * level * exp(-h * fall); }
