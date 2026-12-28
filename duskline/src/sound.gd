class_name Sound
extends Node
## Every sound is synthesised by tools/build_audio.py. This plays them, and keeps the wind honest.

var music := true
var _one := {}
var _pool: Array[AudioStreamPlayer] = []
var _next := 0
var _loops := {}
var _energy := 0.0


func _ready() -> void:
	AudioServer.set_bus_volume_db(0, -2.0)
	AudioServer.add_bus_effect(0, AudioEffectHardLimiter.new())
	for f: String in ["fire", "attach", "grip", "wrap", "release", "boost", "miss", "land", "bump", "grab", "jump", "click", "gate0", "gate1", "gate2", "gate3", "gate4", "finish"]:
		_one[StringName(f)] = load("res://assets/audio/%s.wav" % f)
	for i in 14:
		var p := AudioStreamPlayer.new()
		add_child(p)
		_pool.append(p)
	for f: String in ["wind", "hiss", "city", "winch", "winch2", "strain", "music_pad", "music_pluck"]:
		var p := AudioStreamPlayer.new()
		var s: AudioStreamOggVorbis = load("res://assets/audio/%s.ogg" % f.trim_suffix("2"))
		s.loop = true
		p.stream = s
		p.volume_db = -80.0
		add_child(p)
		_loops[f] = p
	for f: String in _loops: _loops[f].play()


func play(what: StringName, level := 1.0, pitch := 1.0) -> void:
	if not _one.has(what) or level <= 0.0: return
	var p := _pool[_next]
	_next = (_next + 1) % _pool.size()
	p.stream = _one[what]
	p.volume_db = linear_to_db(minf(level, 1.4))
	p.pitch_scale = pitch * randf_range(0.97, 1.03) if not String(what).begins_with("gate") and what != &"finish" else 1.0
	p.play()


func _to(f: String, level: float, dt: float, pitch := 0.0, k := 12.0) -> void:
	var p: AudioStreamPlayer = _loops[f]
	p.volume_db = linear_to_db(lerpf(db_to_linear(p.volume_db), maxf(level, 0.0001), 1.0 - exp(-dt * k)))
	if pitch > 0.0: p.pitch_scale = lerpf(p.pitch_scale, clampf(pitch, 0.3, 3.0), 1.0 - exp(-dt * k))


func update(dt: float, speed: float, height: float, lines: Array[SwingLine], near: float) -> void:
	var v := minf(1.0, speed / 48.0)
	_to("wind", v * v * 1.1 + near * v * 0.3, dt, 0.55 + v * 1.1 + near * 0.5)
	_to("hiss", v * v * v * 0.35, dt, 0.8 + v * 0.5)
	_to("city", 0.30 * exp(-maxf(height, 0.0) * 0.012) + 0.05, dt)
	var load := 0.0
	for i in 2:
		var l := lines[i]
		var r := minf(1.0, (l.reel + l.yank * 3.0) / T.REEL_SPEED) if l.state == SwingLine.ATTACHED else 0.0
		if l.slip: r = maxf(r, 0.5)
		_to("winch" if i == 0 else "winch2", r * 0.34, dt, 0.7 + r * 1.1 + l.tension * 0.004, 26.0)
		load = maxf(load, l.tension / T.MAX_TENSION)
	_to("strain", smoothstep(0.25, 1.0, load) * 0.35, dt, 0.8 + load * 0.6, 20.0)
	_energy = lerpf(_energy, v, 1.0 - exp(-dt * 0.35))
	_to("music_pad", 0.34 if music else 0.0, dt, 0.0, 2.0)
	_to("music_pluck", (0.05 + 0.42 * smoothstep(0.08, 0.6, _energy)) if music else 0.0, dt, 0.0, 2.0)
