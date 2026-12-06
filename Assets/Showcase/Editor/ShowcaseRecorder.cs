using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>Dev only: records the Game view to an MP4 with Unity Recorder, for the showcase video.</summary>
public static class ShowcaseRecorder
{
    static RecorderController _controller;

    /// <summary>Start recording (call in Play mode). <paramref name="outputFile"/> is without extension.</summary>
    public static string StartRecording(string outputFile, int width = 1920, int height = 1080, float fps = 30f)
    {
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Showcase";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
        };
        movie.CaptureAudio = false;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
        movie.OutputFile = outputFile;
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRate = fps;
        settings.FrameRatePlayback = FrameRatePlayback.Constant;
        settings.CapFrameRate = true;
        _controller = new RecorderController(settings);
        _controller.PrepareRecording();
        return "recording=" + _controller.StartRecording();
    }

    public static string StopRecording()
    {
        if (_controller == null) return "not recording";
        _controller.StopRecording();
        _controller = null;
        return "stopped";
    }
}
