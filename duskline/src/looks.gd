class_name Looks
## Shared look: sky, tone and accent colours.

const LEFT := Color(1.0, 0.24, 0.50)
const RIGHT := Color(0.20, 1.0, 0.68)
const GOLD := Color(1.0, 0.68, 0.22)


static func accent(hand: int) -> Color:
	return LEFT if hand == 0 else RIGHT


static func shader(name: String) -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = load("res://shaders/%s.gdshader" % name)
	return m


static func environment() -> Environment:
	var e := Environment.new()
	var sky := Sky.new()
	sky.sky_material = shader("sky")
	sky.radiance_size = Sky.RADIANCE_SIZE_32
	e.sky = sky
	e.background_mode = Environment.BG_SKY
	e.ambient_light_source = Environment.AMBIENT_SOURCE_DISABLED       # the shaders light themselves
	e.reflected_light_source = Environment.REFLECTION_SOURCE_DISABLED
	e.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	e.tonemap_exposure = 1.15
	e.tonemap_white = 3.0
	return e
