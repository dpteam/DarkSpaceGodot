extends ColorRect

func _ready() -> void:
    var mat := ShaderMaterial.new()
    mat.shader = load("res://assets/shaders/star_plasma.gdshader")
    var vp := get_viewport_rect().size
    mat.set_shader_parameter("resolution", vp)
    for arg in OS.get_cmdline_user_args():
        if not arg.begins_with("--"):
            continue
        var kv := arg.substr(2).split("=", true, 1)
        if kv.size() != 2:
            continue
        var key := kv[0]
        var val := kv[1]
        match key:
            "seed", "speed", "intensity", "star_radius_base", "brightness_bias":
                mat.set_shader_parameter(key, float(val))
            "quality":
                mat.set_shader_parameter(key, int(val))
            "use_aces":
                mat.set_shader_parameter(key, val == "1")
    material = mat
    color = Color(0, 0, 0, 1)
