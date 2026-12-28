extends SceneTree
## Writes openxr_action_map.tres: only what the game reads, only for controllers a Quest can have.
##   godot --headless -s tools/make_action_map.gd
const KEEP := ["trigger", "trigger_touch", "grip", "primary", "primary_touch", "menu_button", "ax_button", "ax_touch", "by_button", "by_touch", "aim_pose", "grip_pose", "haptic"]
const HANDS := ["/user/hand/left", "/user/hand/right"]
func _initialize() -> void:
	var all := OpenXRActionMap.new()
	all.create_default_action_sets()
	var map := OpenXRActionMap.new()
	var from: OpenXRActionSet = all.get_action_set(0)
	var set_ := OpenXRActionSet.new()
	set_.resource_name = from.resource_name; set_.localized_name = from.localized_name; set_.priority = from.priority
	for a: OpenXRAction in from.actions.duplicate():        # adding one to the new set takes it out of the old
		if a.resource_name in KEEP:
			a.toplevel_paths = PackedStringArray(HANDS)
			set_.add_action(a)
	map.add_action_set(set_)
	for p: OpenXRInteractionProfile in all.interaction_profiles:
		if not p.interaction_profile_path.contains("touch"): continue
		var q := OpenXRInteractionProfile.new()
		q.interaction_profile_path = p.interaction_profile_path
		var list := []
		for b: OpenXRIPBinding in p.bindings:
			if b.action and b.action.resource_name in KEEP:
				var c := OpenXRIPBinding.new()
				c.action = b.action; c.binding_path = b.binding_path
				list.append(c)
		q.bindings = list
		map.add_interaction_profile(q)
		print(q.interaction_profile_path, "  ", list.map(func(b: OpenXRIPBinding) -> String: return b.action.resource_name + "=" + b.binding_path.trim_prefix("/user/hand/")))
	# Any controller the runtime does not know falls back to this one: a trigger and a menu button.
	var simple := OpenXRInteractionProfile.new()
	simple.interaction_profile_path = "/interaction_profiles/khr/simple_controller"
	var basic := []
	for a: OpenXRAction in set_.actions:
		var path: String = {trigger = "input/select/click", menu_button = "input/menu/click", aim_pose = "input/aim/pose", grip_pose = "input/grip/pose", haptic = "output/haptic"}.get(a.resource_name, "")
		if path == "": continue
		for hand: String in HANDS:
			var c := OpenXRIPBinding.new()
			c.action = a; c.binding_path = hand + "/" + path
			basic.append(c)
	simple.bindings = basic
	map.add_interaction_profile(simple)
	print("saved: ", ResourceSaver.save(map, "res://openxr_action_map.tres"))
	quit()
