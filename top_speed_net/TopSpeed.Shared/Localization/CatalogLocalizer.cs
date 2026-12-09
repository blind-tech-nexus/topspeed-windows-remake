using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GetText;

namespace TopSpeed.Localization
{
    internal sealed class CatalogLocalizer : ITextLocalizer
    {
        private readonly Catalog _primaryCatalog;

        private CatalogLocalizer(Catalog primaryCatalog)
        {
            _primaryCatalog = primaryCatalog;
        }

        public static ITextLocalizer Create(string? languageCode, string languagesRoot)
        {
            if (string.IsNullOrWhiteSpace(languagesRoot))
                return PassthroughLocalizer.Instance;

            if (IsSourceLanguage(languageCode))
                return PassthroughLocalizer.Instance;

            var primaryCatalog = TryLoadCatalog(languageCode, languagesRoot);
            if (primaryCatalog == null)
                return PassthroughLocalizer.Instance;

            return new CatalogLocalizer(primaryCatalog);
        }

        public string Translate(string messageId)
        {
            if (string.IsNullOrWhiteSpace(messageId))
                return string.Empty;

            var resolved = _primaryCatalog.GetStringDefault(messageId, messageId);
            if (!string.Equals(resolved, messageId, StringComparison.Ordinal))
                return resolved;

            return messageId;
        }

        public string Translate(string context, string messageId)
        {
            if (string.IsNullOrWhiteSpace(messageId))
                return string.Empty;

            if (TryGetContextTranslation(_primaryCatalog, context, messageId, out var translated))
                return translated;

            return Translate(messageId);
        }

        private static bool TryGetContextTranslation(Catalog catalog, string context, string messageId, out string translation)
        {
            translation = string.Empty;
            if (catalog == null || string.IsNullOrWhiteSpace(context) || string.IsNullOrWhiteSpace(messageId))
                return false;

            var key = context + Catalog.CONTEXTGLUE + messageId;
            if (!catalog.Translations.TryGetValue(key, out var forms) || forms == null || forms.Length == 0)
                return false;

            var form = forms[0];
            if (string.IsNullOrWhiteSpace(form))
                return false;

            translation = form;
            return true;
        }

        private static Catalog? TryLoadCatalog(string? languageCode, string languagesRoot)
        {
            foreach (var candidate in BuildLanguageCandidates(languageCode))
            {
                var moFile = Path.Combine(languagesRoot, candidate, "messages.mo");
                if (!File.Exists(moFile))
                    continue;

                try
                {
                    using var stream = File.OpenRead(moFile);
                    // A truncated or half-written catalog must never reach the
                    // gettext parser; treating it as absent falls back to source
                    // text instead of crashing or showing garbage.
                    if (!HasValidHeader(stream))
                        continue;
                    stream.Position = 0;
                    return new Catalog(stream, ResolveCulture(candidate));
                }
                catch
                {
                    continue;
                }
            }

            return null;
        }

        // GNU gettext .mo files start with magic 0x950412de (little-endian) or
        // 0xde120495 (big-endian), followed by a revision and offsets.
        private static bool HasValidHeader(Stream stream)
        {
            if (stream == null || stream.Length < 12)
                return false;

            var header = new byte[4];
            var read = stream.Read(header, 0, header.Length);
            if (read != header.Length)
                return false;

            var magic = (uint)(header[0] | (header[1] << 8) | (header[2] << 16) | (header[3] << 24));
            return magic == 0x950412deu || magic == 0xde120495u;
        }

        private static IEnumerable<string> BuildLanguageCandidates(string? languageCode)
        {
            var normalized = LanguageCode.Normalize(languageCode);
            if (normalized.Length > 0)
                yield return normalized;
        }

        private static bool IsSourceLanguage(string? languageCode)
        {
            var normalized = LanguageCode.Normalize(languageCode);
            if (string.IsNullOrWhiteSpace(normalized))
                return true;

            if (string.Equals(normalized, "en", StringComparison.OrdinalIgnoreCase))
                return true;

            return normalized.StartsWith("en-", StringComparison.OrdinalIgnoreCase);
        }

        private static CultureInfo ResolveCulture(string languageCode)
        {
            return LanguageCode.TryResolveCulture(languageCode) ?? CultureInfo.InvariantCulture;
        }

    }
}
