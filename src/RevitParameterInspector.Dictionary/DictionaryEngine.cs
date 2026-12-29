using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RevitParameterInspector.Core.Models;

namespace RevitParameterInspector.Dictionary;

/// <summary>
/// Convenience entry point tying <see cref="DictionaryLoader"/>, <see cref="DictionaryTermMatcher"/>,
/// and <see cref="DictionaryResolver"/> together: load every priority tier for a locale and
/// hand back a ready-to-use resolver. Loading problems never throw - they surface as
/// <see cref="DictionaryEngineLoadResult.Warnings"/> instead (HANDOFF Sections 5.2, 20.4, 35, 37).
/// </summary>
public static class DictionaryEngine
{
    private static readonly object CacheLock = new();
    private static string? _cachedKey;
    private static string? _cachedFingerprint;
    private static IReadOnlyDictionary<string, DictionaryTermInfo>? _cachedTerms;
    private static IReadOnlyList<string>? _cachedWarnings;

    /// <summary>
    /// Loads dictionary terms for <paramref name="locale"/> from each directory in
    /// <paramref name="directoriesInPriorityOrder"/> (first = highest priority, e.g. a user
    /// override folder, then a community folder, then the built-in directory shipped with
    /// the add-in - see HANDOFF Section 20.3).
    ///
    /// The parsed term index is cached across calls, because callers load it per inspection:
    /// every inspect, every Reselect, and every research-by-id hyperlink click re-enters here.
    /// Re-reading and re-deserializing the built-in dictionary each time is pure repeat work -
    /// with the generated BuiltInCategory/BuiltInParameter files it is over a megabyte of JSON
    /// and several thousand objects per click.
    /// </summary>
    public static DictionaryEngineLoadResult Load(IEnumerable<string> directoriesInPriorityOrder, string locale)
    {
        var directories = directoriesInPriorityOrder?.ToList() ?? new List<string>();
        var key = string.Join("|", directories) + "||" + locale;
        var fingerprint = BuildFingerprint(directories, locale);

        lock (CacheLock)
        {
            if (_cachedTerms is null || _cachedKey != key || _cachedFingerprint != fingerprint)
            {
                var warnings = new List<string>();
                var tiers = new List<IReadOnlyList<DictionaryTermInfo>>();

                foreach (var directory in directories)
                {
                    var result = DictionaryLoader.LoadFromDirectory(directory, locale);
                    tiers.Add(result.Terms);
                    warnings.AddRange(result.Warnings);
                }

                _cachedTerms = DictionaryTermMatcher.Merge(tiers);
                _cachedWarnings = warnings;
                _cachedKey = key;
                _cachedFingerprint = fingerprint;
            }

            // A fresh resolver every call, always. DictionaryResolver accumulates the terms it
            // resolved and the ones it could not, and ElementContextSnapshotBuilder copies both
            // onto the snapshot - so a shared resolver would leak the previous element's terms
            // into this element's Dictionary tab. Only the parsed term index is shared, and
            // nothing mutates a DictionaryTermInfo after load.
            return new DictionaryEngineLoadResult(new DictionaryResolver(_cachedTerms), _cachedWarnings!);
        }
    }

    /// <summary>Drops the cached term index; the next <see cref="Load"/> re-reads from disk.</summary>
    public static void ClearCache()
    {
        lock (CacheLock)
        {
            _cachedKey = null;
            _cachedFingerprint = null;
            _cachedTerms = null;
            _cachedWarnings = null;
        }
    }

    /// <summary>
    /// Cheap "did the dictionary files change?" signature: every file's name, length, and last
    /// write time, without opening any of them. A contributor editing a JSON file next to the
    /// built add-in still sees their change on the next inspect, with no Revit restart - a stat
    /// per file costs far less than parsing every file per click.
    /// </summary>
    private static string BuildFingerprint(IEnumerable<string> directories, string locale)
    {
        var fingerprint = new StringBuilder();

        foreach (var directory in directories)
        {
            var localeDirectory = Path.Combine(directory, locale);
            fingerprint.Append(localeDirectory).Append('>');

            string[] files;
            try
            {
                files = Directory.Exists(localeDirectory)
                    ? Directory.GetFiles(localeDirectory, "*.json", SearchOption.TopDirectoryOnly)
                    : new string[0];
            }
            catch
            {
                // Unreadable directory: fall through to the loader, which reports it as a warning.
                fingerprint.Append("?;");
                continue;
            }

            foreach (var file in files.OrderBy(path => path, System.StringComparer.Ordinal))
            {
                try
                {
                    var info = new FileInfo(file);
                    fingerprint
                        .Append(info.Name).Append(':')
                        .Append(info.Length).Append(':')
                        .Append(info.LastWriteTimeUtc.Ticks).Append(';');
                }
                catch
                {
                    fingerprint.Append(file).Append(":?;");
                }
            }
        }

        return fingerprint.ToString();
    }
}
