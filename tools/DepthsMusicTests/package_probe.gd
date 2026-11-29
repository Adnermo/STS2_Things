extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    assert(ProjectSettings.load_resource_pack(args[0]))
    var manifest = JSON.parse_string(FileAccess.get_file_as_string(args[1]))
    var streams = []
    for role in manifest.assets:
        var asset = manifest.assets[role]
        var stream = load(asset.path)
        assert(stream is AudioStreamOggVorbis, role)
        assert(abs(stream.get_length() - asset.frames / 48000.0) <= 1.0 / 48000, role)
        assert(stream.loop == asset.loop, role)
        assert(stream.loop_offset == 0, role)
        streams.append(stream)
    print(JSON.stringify({"packaged_music_resources": streams.size(), "static_memory_bytes": OS.get_static_memory_usage()}))
    quit(0)
