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

    public readonly record struct CompletionContext(string Prefix, string Token, bool IsCommand, IReadOnlyList<string> Matches);

    public static CompletionContext GetSuggestions(
        string? input,
        IReadOnlyList<string> commands,
        Func<string, int, IEnumerable<string>>? argProvider,
        int maxResults = 12)
    {
        if (string.IsNullOrWhiteSpace(input) || maxResults <= 0)
        {
            return new CompletionContext("", "", true, Array.Empty<string>());
        }

        string trimmedStart = input.TrimStart();
        int spaceIdx = trimmedStart.IndexOf(' ');

        if (spaceIdx < 0)
        {
            var matches = RankCandidates(commands, trimmedStart, maxResults);
            if (matches.Count == 1 && matches[0].Equals(trimmedStart, StringComparison.OrdinalIgnoreCase))
            {
                return new CompletionContext("", trimmedStart, true, Array.Empty<string>());
            }
            return new CompletionContext("", trimmedStart, true, matches);
        }

        int lastSpace = trimmedStart.LastIndexOf(' ');
        string prefix = trimmedStart[..(lastSpace + 1)];
        string token = trimmedStart[(lastSpace + 1)..];
        string cmd = trimmedStart[..spaceIdx];
        int argIndex = prefix.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length - 1;

        if (argProvider == null)
        {
            return new CompletionContext(prefix, token, false, Array.Empty<string>());
        }

        var rawArgs = argProvider(cmd, argIndex);
        if (rawArgs == null)
        {
            return new CompletionContext(prefix, token, false, Array.Empty<string>());
        }

        var argMatches = RankCandidates(rawArgs, token, maxResults);
        if (argMatches.Count == 1 && argMatches[0].Equals(token, StringComparison.OrdinalIgnoreCase))
        {
            return new CompletionContext(prefix, token, false, Array.Empty<string>());
        }
        return new CompletionContext(prefix, token, false, argMatches);
    }

    public static string ApplySuggestion(CompletionContext context, string suggestion)
    {
        return context.IsCommand ? $"{suggestion} " : $"{context.Prefix}{suggestion}";
    }

    private static List<string> RankCandidates(IEnumerable<string> rawCandidates, string token, int maxResults)
    {
        var distinct = rawCandidates
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var prefixMatches = distinct
            .Where(c => c.StartsWith(token, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (token.Length > 0 && prefixMatches.Count < maxResults)
        {
            var prefixSet = new HashSet<string>(prefixMatches, StringComparer.OrdinalIgnoreCase);
            var substringMatches = distinct
                .Where(c => !prefixSet.Contains(c) && c.Contains(token, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase);
            prefixMatches.AddRange(substringMatches);
        }

        if (prefixMatches.Count > maxResults)
        {
            prefixMatches.RemoveRange(maxResults, prefixMatches.Count - maxResults);
        }
        return prefixMatches;
    }
}
