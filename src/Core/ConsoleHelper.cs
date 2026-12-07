using System;
using System.Collections.Generic;
using System.Linq;

namespace AIOTweaks.Core;

/// <summary>
/// Pure C# helpers for debug console log filtering and command/argument tab completion.
/// </summary>
public static class ConsoleHelper
{
    public readonly record struct ConsoleLogEntry(string Bbcode, string PlainText, bool IsWarnOrError, bool AlwaysVisible = false);

    public static string EscapeBbCode(string? text)
    {
        return string.IsNullOrEmpty(text) ? string.Empty : text.Replace("[", "[lb]");
    }

    public static IEnumerable<ConsoleLogEntry> CreateColoredEntries(string rawText, string color, bool isWarnOrError, bool alwaysVisible = false)
    {
        if (string.IsNullOrEmpty(rawText))
        {
            yield return new ConsoleLogEntry($"[color={color}][/color]", string.Empty, isWarnOrError, alwaysVisible);
            yield break;
        }

        string normalized = rawText.Replace("\r\n", "\n").Replace('\r', '\n');
        foreach (string line in normalized.Split('\n'))
        {
            yield return new ConsoleLogEntry($"[color={color}]{EscapeBbCode(line)}[/color]", line, isWarnOrError, alwaysVisible);
        }
    }

    public static bool MatchesFilter(ConsoleLogEntry entry, bool warnAndErrorOnly, string? searchQuery)
    {
        if (entry.AlwaysVisible)
        {
            return true;
        }

        if (warnAndErrorOnly && !entry.IsWarnOrError)
        {
            return false;
        }

        string query = searchQuery?.Trim() ?? "";
        return query.Length == 0 || entry.PlainText.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    public static IEnumerable<ConsoleLogEntry> FilterLogEntries(
        IEnumerable<ConsoleLogEntry> entries,
        bool warnAndErrorOnly,
        string? searchQuery)
    {
        foreach (var entry in entries)
        {
            if (MatchesFilter(entry, warnAndErrorOnly, searchQuery))
            {
                yield return entry;
            }
        }
    }

    public static string FindLongestCommonPrefix(IReadOnlyList<string> candidates)
    {
        if (candidates.Count == 0) return "";

        string first = candidates[0];
        int prefixLen = first.Length;

        for (int i = 1; i < candidates.Count; i++)
        {
            string current = candidates[i];
            int limit = Math.Min(prefixLen, current.Length);
            int j = 0;
            while (j < limit && char.ToUpperInvariant(first[j]) == char.ToUpperInvariant(current[j]))
            {
                j++;
            }
            prefixLen = j;
            if (prefixLen == 0) break;
        }

        return first[..prefixLen];
    }

    public static (string? CompletedText, IReadOnlyList<string> Matches) CompleteInput(
        string input,
        IReadOnlyList<string> commands,
        Func<string, IEnumerable<string>>? argProvider)
    {
        string trimmed = input.TrimStart();
        int spaceIdx = trimmed.IndexOf(' ');

        if (spaceIdx < 0)
        {
            var matches = commands
                .Where(c => c.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (matches.Count == 1)
            {
                return ($"{matches[0]} ", matches);
            }
            if (matches.Count > 1)
            {
                string lcp = FindLongestCommonPrefix(matches);
                if (lcp.Length > trimmed.Length)
                {
                    return (lcp, matches);
                }
            }
            return (null, matches);
        }

        string cmd = trimmed[..spaceIdx];
        string arg = trimmed[(spaceIdx + 1)..];
        if (arg.Contains(' ') || argProvider == null)
        {
            return (null, Array.Empty<string>());
        }

        var rawArgs = argProvider(cmd)?
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (rawArgs == null || rawArgs.Count == 0)
        {
            return (null, Array.Empty<string>());
        }

        var argMatches = rawArgs
            .Where(a => a.StartsWith(arg, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (argMatches.Count == 0 && arg.Length > 0)
        {
            argMatches = rawArgs
                .Where(a => a.Contains(arg, StringComparison.OrdinalIgnoreCase))
                .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        if (argMatches.Count == 1)
        {
            return ($"{cmd} {argMatches[0]}", argMatches);
        }
        if (argMatches.Count > 1)
        {
            string lcp = FindLongestCommonPrefix(argMatches);
            if (lcp.Length > arg.Length && lcp.StartsWith(arg, StringComparison.OrdinalIgnoreCase))
            {
                return ($"{cmd} {lcp}", argMatches);
            }
        }
        return (null, argMatches);
    }
}
