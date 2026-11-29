extends SceneTree

# Run using Godot 4.5.1 --headless --path <isolated project> --script <this file>
# -- <absolute release02 directory>. No audio device or player save is needed.
func _initialize():
    var folder = OS.get_cmdline_user_args()[0]
    var streams = []
    var refs = []
    var sync = AudioStreamSynchronized.new()
    sync.stream_count = 3
    var names = ["explore", "combat", "event"]
    for i in range(3):
        var s = AudioStreamOggVorbis.load_from_file(folder.path_join(names[i] + ".ogg"))
        assert(s != null)
        assert(abs(s.get_length() - 12068571.0 / 48000.0) < 1.0 / 48000)
        s.loop = true
        streams.append(s)
        sync.set_sync_stream(i, s)
        sync.set_sync_stream_volume(i, -INF)
        var reference = s.instantiate_playback()
        reference.start()
        refs.append(reference)
    var playback = sync.instantiate_playback()
    playback.start()
    var peak_error = 0.0
    var frames = 0
    var loops = 12068571 * 3 + 8192
    var block = 0
    while frames < loops:
        # Variable block sizes exercise boundaries independently of render-frame timing.
        var count = mini([256, 1024, 4096, 8192][block % 4], loops - frames)
        var selected = (block / 137) as int % 4 # 3 = all silent, later resume
        for i in range(3):
            sync.set_sync_stream_volume(i, 0.0 if i == selected else -INF)
        var mixed = playback.mix_audio(1.0, count)
        for i in range(3):
            var reference = refs[i].mix_audio(1.0, count)
            if i == selected:
                for j in range(count):
                    peak_error = maxf(peak_error, (mixed[j] - reference[j]).length())
        if selected == 3:
            for sample in mixed: assert(sample == Vector2.ZERO)
        frames += count
        block += 1
    assert(peak_error < 0.000001)
    print(JSON.stringify({"frames": frames, "peak_error": peak_error, "loops": playback.get_loop_count(), "static_memory_bytes": OS.get_static_memory_usage()}))
    quit(0)
