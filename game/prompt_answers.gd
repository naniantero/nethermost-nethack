class_name PromptAnswers
## A Command ring that answers the Core's open prompt, so touch and gamepad
## can answer what the keyboard answers: "In what direction?" gets a compass
## (the middle is the Hero's own Tile), a yes/no-style prompt one entry per
## choice. Empty when the prompt needs no ring.

const COMPASS := [["N", "k"], ["NE", "u"], ["E", "l"], ["SE", "n"], ["S", "j"], ["SW", "b"], ["W", "h"],
	["NW", "y"]] # clockwise from the top of the screen: the camera looks north
const NAMES := {"y": "Yes", "n": "No", "q": "Quit", "a": "All"}


## {entries, title, center} or {}.
static func for_prompt(s: Dictionary) -> Dictionary:
	var prompt: String = s.get("prompt", "")
	if prompt == "":
		return {}
	var choices: String = s.get("choices", "").get_slice(char(27), 0) # after ESC: hidden answers
	if choices != "":
		var entries := []
		for c in choices:
			if c == "#": # "type a count": keyboard only
				continue
			entries.append({"label": NAMES.get(c, c), "keys": PackedInt32Array([c.unicode_at(0)])})
		return {"entries": entries, "title": _short(prompt), "center": {}}
	if "direction" in prompt:
		var entries := []
		for d in COMPASS:
			entries.append({"label": d[0], "keys": PackedInt32Array([d[1].unicode_at(0)])})
		return {"entries": entries, "title": "Self",
			"center": {"label": "Self", "keys": PackedInt32Array([".".unicode_at(0)])}}
	return {}


## The prompt cut to fit the ring's middle; the MessageLog shows it whole.
static func _short(prompt: String) -> String:
	return prompt if prompt.length() <= 14 else "?"
