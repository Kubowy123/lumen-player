using LumenPlayer.Core.Helpers;

namespace LumenPlayer.Core.Services;

public static class MediaFileEnumerator
{
    public static IReadOnlyList<string> EnumerateMediaFiles(string folder, bool recursive = true)
    {
        var results = new List<string>();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return results;
        }

        var pending = new Stack<string>();
        pending.Push(folder);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            try
            {
                foreach (var file in Directory.EnumerateFiles(current))
                {
                    if (SupportedFormats.IsMediaFile(file))
                    {
                        results.Add(file);
                    }
                }

                if (recursive)
                {
                    foreach (var directory in Directory.EnumerateDirectories(current))
                    {
                        var name = Path.GetFileName(directory);
                        if (name.StartsWith('.') ||
                            name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        pending.Push(directory);
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Pomijamy katalogi bez uprawnień.
            }
            catch (IOException)
            {
                // Pomijamy katalogi, które zniknęły w trakcie skanowania.
            }
        }

        results.Sort(NaturalStringComparer.Instance);
        return results;
    }
}
