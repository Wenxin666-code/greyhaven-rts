# Run from the project root with Godot --headless --path game --script ../scripts/pack-radio.gd
extends SceneTree

const CELL := 160
# Mouth centres measured on the untrimmed 443px reference cells.
const MOUTHS := [
	Vector2(205, 282), Vector2(254, 291), Vector2(242, 250), Vector2(276, 294),
	Vector2(294, 267), Vector2(268, 251), Vector2(251, 264)
]

# Edges follow the neckline and the lower edge of headwear in the original
# 443 px cells. Keep the original face, skin and hair in both animation frames.
const COATS := [
	[0, 398, 122, 388, 157, 334, 191, 334, 209, 359, 358, 300, 443, 380],
	[0, 328, 65, 267, 107, 277, 218, 367, 258, 391, 290, 354, 325, 338, 443, 425],
	[0, 328, 72, 267, 105, 280, 250, 344, 287, 360, 310, 326, 340, 340, 443, 425],
	[0, 373, 100, 296, 143, 299, 267, 355, 291, 368, 303, 349, 443, 429],
	[0, 350, 92, 275, 145, 259, 258, 305, 304, 317, 360, 301, 443, 406],
	[0, 355, 79, 267, 123, 277, 165, 331, 260, 394, 326, 330, 443, 407],
	[0, 339, 85, 292, 132, 302, 267, 390, 304, 342, 349, 317, 443, 407]
]
const HEADWEAR := {
	0: [0, -20, 313, -20, 339, 142, 330, 245, 386, 259, 443, 252],
	1: [0, 130, 98, 147, 178, 122, 268, 124, 347, 138, 443, 172],
	5: [0, 217, 109, 186, 145, 132, 194, 94, 250, 76, 330, 78, 443, 146]
}

func edge_y(edge: Array, x: float) -> float:
	for k in range(2, edge.size(), 2):
		if x <= edge[k]:
			return lerpf(edge[k - 1], edge[k + 1], inverse_lerp(edge[k - 2], edge[k], x))
	return edge.back()

func apply_uniform(tile: Image, uniform_tile: Image, i: int) -> void:
	for x in range(CELL):
		var px := 3.0 + (x + 0.5) * 437.0 / CELL
		var collar := edge_y(COATS[i], px)
		var cap := edge_y(HEADWEAR[i], px) if HEADWEAR.has(i) else -20.0
		for y in range(CELL):
			var py := 3.0 + (y + 0.5) * 437.0 / CELL
			var weight := smoothstep(-5.0, 5.0, maxf(py - collar, cap - py))
			if weight > 0.0:
				tile.set_pixel(x, y, tile.get_pixel(x, y).lerp(uniform_tile.get_pixel(x, y), weight))

func frame(sheet: Image, i: int) -> Image:
	var size := sheet.get_size()
	var cell := Vector2(size) / Vector2(4, 2)
	var corner := (cell * Vector2(i % 4, floori(i / 4.0))).round()
	var tile := sheet.get_region(Rect2i(Vector2i(corner), Vector2i(cell)).grow(-3))
	tile.convert(Image.FORMAT_RGB8)
	tile.resize(CELL, CELL, Image.INTERPOLATE_LANCZOS)
	return tile

func _init() -> void:
	var dir := ProjectSettings.globalize_path("res://../art/source/radio-v01")
	var rest := Image.load_from_file(dir.path_join("radio-rest.png"))
	var talk := Image.load_from_file(dir.path_join("radio-talk.png"))
	var uniforms := Image.load_from_file(dir.path_join("radio-uniforms.png"))
	if rest == null or talk == null or uniforms == null or rest.get_size() != talk.get_size() or rest.get_size() != uniforms.get_size():
		push_error("Mismatched radio sheets")
		quit(1)
		return
	var atlas := Image.create_empty(CELL * 4, CELL * 4, false, Image.FORMAT_RGB8)
	var rect := Rect2i(0, 0, CELL, CELL)
	for i in range(8):
		var tile := frame(rest, i)
		if i < COATS.size():
			apply_uniform(tile, frame(uniforms, i), i)
		var pos := Vector2i(i % 4, floori(i / 4.0)) * CELL
		atlas.blit_rect(tile, rect, pos)
		if i < MOUTHS.size():
			# Keep the shoulders, eyes and hair completely still between exposure frames.
			var speech := frame(talk, i)
			var centre: Vector2 = (MOUTHS[i] - Vector2(3, 3)) * CELL / 437.0
			for y in range(CELL):
				for x in range(CELL):
					var r := ((Vector2(x, y) - centre) / Vector2(23, 14)).length()
					if r < 1.0:
						var fade := smoothstep(0.66, 1.0, r)
						tile.set_pixel(x, y, speech.get_pixel(x, y).lerp(tile.get_pixel(x, y), fade))
		atlas.blit_rect(tile, rect, pos + Vector2i(0, CELL * 2))
	var err := atlas.save_png(dir.path_join("radio-faces.png"))
	if err != OK:
		push_error(error_string(err))
	quit(0 if err == OK else 1)
