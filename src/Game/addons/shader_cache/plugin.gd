@tool
extends EditorPlugin

var _export: EditorExportPlugin


func _enter_tree() -> void:
	_export = Export.new()
	add_export_plugin(_export)


func _exit_tree() -> void:
	remove_export_plugin(_export)


class Export extends EditorExportPlugin:
	## Where the engine looks in a finished game. An export leaves this folder out by itself.
	const FOLDER := "res://.godot/shader_cache"

	func _get_name() -> String:
		return "shader_cache"

	func _export_begin(_features: PackedStringArray, _is_debug: bool, _path: String, _flags: int) -> void:
		print("%d translated shaders go into the package" % _add(FOLDER))

	func _add(folder: String) -> int:
		if not DirAccess.dir_exists_absolute(folder):
			return 0
		var count := 0
		for file in DirAccess.get_files_at(folder):
			add_file(folder.path_join(file), FileAccess.get_file_as_bytes(folder.path_join(file)), false)
			count += 1
		for inner in DirAccess.get_directories_at(folder):
			count += _add(folder.path_join(inner))
		return count
