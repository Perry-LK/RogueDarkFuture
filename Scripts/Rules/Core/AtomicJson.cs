using System.Text.Json;

namespace FutureDark.Rules;

internal static class AtomicJson
{
    public static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, Options);
                stream.Flush(true);
            }
            Replace(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>
    /// Virus scanners and sync clients briefly hold freshly written files on Windows, and a replace over a held
    /// file is refused. A few short retries turn that transient refusal into a slightly slower save.
    /// </summary>
    private static void Replace(string temporary, string path)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { File.Move(temporary, path, true); return; }
            catch (Exception error) when (attempt < 5 && error is IOException or UnauthorizedAccessException)
            { System.Threading.Thread.Sleep(15 << attempt); }
        }
    }
}
