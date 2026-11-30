using System.Text.RegularExpressions;

namespace db1.Helpers
{
    public sealed record RoomDescription(string? Intro, IReadOnlyList<string> Points);

    public static partial class RoomDescriptionFormatter
    {
        public static RoomDescription Parse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new RoomDescription(null, []);

            var rawLines = text
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToList();

            if (rawLines.Count == 0)
                return new RoomDescription(null, []);

            string rawIntro;
            IEnumerable<string> rawPoints;

            if (rawLines.Count >= 2)
            {
                rawIntro = rawLines[0];
                rawPoints = rawLines.Skip(1);
            }
            else
            {
                var sentences = SentenceSplitRegex().Split(rawLines[0])
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();

                if (sentences.Count == 0)
                    return new RoomDescription(null, []);

                rawIntro = sentences[0];
                rawPoints = sentences.Skip(1);
            }

            var intro = EnsureTrailingPunctuation(rawIntro);
            var points = new List<string>();

            foreach (var p in rawPoints)
            {
                var cleaned = BulletPrefixRegex().Replace(p, "").Trim();
                cleaned = cleaned.TrimEnd('.').Trim();
                if (cleaned.Length > 0)
                    points.Add(cleaned);
            }

            return new RoomDescription(intro, points);
        }

        private static string? EnsureTrailingPunctuation(string text)
        {
            var trimmed = text.Trim();
            if (trimmed.Length == 0)
                return null;

            char last = trimmed[^1];
            return last is '.' or '!' or '?' ? trimmed : $"{trimmed}.";
        }

        [GeneratedRegex(@"(?<=[.!?])\s+(?=[A-Z0-9])")]
        private static partial Regex SentenceSplitRegex();

        [GeneratedRegex(@"^(?:[-*•–—]+|\d+[.)])\s*")]
        private static partial Regex BulletPrefixRegex();
    }
}

