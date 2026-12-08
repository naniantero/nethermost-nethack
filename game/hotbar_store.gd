class_name HotbarStore
extends RefCounted
## The hotbar's saved settings in a ConfigFile: the Common tab's Command labels (shared by every
## character) and the Items and Spells pins per character name. Every change saves at once.

var _path: String
var _cfg := ConfigFile.new()


func _init(path := "user://hotbar.cfg") -> void:
	_path = path
	_cfg.load(path) # a missing file is an empty store


## The Common tab's Command labels; "" is an empty slot.
func common() -> Array:
	return _cfg.get_value("common", "slots", HotbarSlots.DEFAULT_COMMON.duplicate())


## Puts the Command `label` ("" empties it) in Common slot n.
func set_common(n: int, label: String) -> void:
	var c := common()
	while c.size() <= n:
		c.append("")
	c[n] = label
	_cfg.set_value("common", "slots", c)
	_save()


## Slot number -> pinned letter, for a character's tab ("items", "spells").
func pins(character: String, tab: String) -> Dictionary:
	return _cfg.get_value("pins:" + character, tab, {})


## Pins `letter` to slot n; a letter pinned elsewhere moves.
func set_pin(character: String, tab: String, n: int, letter: String) -> void:
	var p := pins(character, tab)
	for k in p.keys():
		if p[k] == letter:
			p.erase(k)
	p[n] = letter
	_cfg.set_value("pins:" + character, tab, p)
	_save()


func unpin(character: String, tab: String, n: int) -> void:
	var p := pins(character, tab)
	p.erase(n)
	_cfg.set_value("pins:" + character, tab, p)
	_save()


func _save() -> void:
	_cfg.save(_path)
