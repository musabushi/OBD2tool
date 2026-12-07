namespace AudiAI.Communication.J2534;

public sealed class PhysicalFileProbe : IFileProbe
{
    public bool Exists(string path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path);
}
