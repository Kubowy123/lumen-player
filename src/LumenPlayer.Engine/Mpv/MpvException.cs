namespace LumenPlayer.Engine.Mpv;

public class MpvException : Exception
{
    public MpvException(string message) : base(message) { }
    public MpvException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class MpvCommandException : MpvException
{
    public MpvCommandException(string command, string error) : base($"mpv odrzucił polecenie '{command}': {error}")
    {
        Command = command;
        Error = error;
    }

    public string Command { get; }
    public string Error { get; }
}

public sealed class MpvNotFoundException : MpvException
{
    public MpvNotFoundException(string message) : base(message) { }
}

public sealed class MpvProcessExitedException : MpvException
{
    public MpvProcessExitedException(string message, int? exitCode) : base(message)
    {
        ExitCode = exitCode;
    }

    public int? ExitCode { get; }
}
