using System;
using System.Globalization;
using TopSpeed.Localization;

namespace TopSpeed.Protocol
{
    // Shared limits and validation for the private side messenger. Both the
    // client and the server call these helpers so a message that one side
    // accepts can never be rejected by the other.
    public static class SideMessageRules
    {
        public const int MaxTextLength = 1024;
        public const int MaxFileNameLength = 128;
        public const int MaxReplyPreviewLength = 192;
        public const int MaxMessageBytes = 1600;
        public const int MaxAttachmentBytes = 200 * 1024 * 1024;
        public const int MaxConversationMessages = 100;
        public const int HistoryReplayChunkLimit = 100;

        // The rider asked for these document, image, audio, and video formats.
        // Extensions are stored without the leading dot and compared in a
        // culture-invariant, case-insensitive way.
        private static readonly string[] SupportedExtensions =
        {
            // Documents and data.
            "exe", "json", "docx", "doc", "xlsx", "xlxs", "xls", "pptx", "ppt", "pdf", "txt", "csv", "rtf", "xml", "html", "htm", "md",
            // Images.
            "png", "jfif", "ico", "jpeg", "jpg", "gif", "bmp", "webp", "tif", "tiff", "svg", "heic",
            // Audio.
            "wav", "mp3", "m4a", "ogg", "oga", "flac", "flag", "aac", "opus", "wma", "aiff", "aif",
            // Video.
            "mp4", "m4v", "mkv", "avi", "mov", "webm", "wmv", "flv", "mpeg", "mpg", "3gp", "ts",
            // Archives.
            "zip", "rar", "7z", "tar", "gz"
        };

        private static readonly string[] VoiceExtensions = { "wav", "mp3", "m4a", "ogg", "oga", "flac", "opus" };

        public static bool IsValidText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;
            return text!.Trim().Length <= MaxTextLength;
        }

        public static bool IsValidFileName(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            var trimmed = fileName!.Trim();
            if (trimmed.Length > MaxFileNameLength)
                return false;

            // A stored file name is displayed and used as a download name, so
            // path separators must never reach it.
            return trimmed.IndexOf('/') < 0
                && trimmed.IndexOf('\\') < 0
                && trimmed.IndexOf(':') < 0;
        }

        public static bool IsValidAttachmentLength(uint totalBytes)
        {
            return totalBytes > 0 && totalBytes <= MaxAttachmentBytes;
        }

        public static bool IsSupportedExtension(string? fileName)
        {
            var extension = NormalizeExtension(fileName);
            if (extension.Length == 0)
                return false;
            return Array.IndexOf(SupportedExtensions, extension) >= 0;
        }

        public static bool IsVoiceExtension(string? fileName)
        {
            var extension = NormalizeExtension(fileName);
            if (extension.Length == 0)
                return false;
            return Array.IndexOf(VoiceExtensions, extension) >= 0;
        }

        public static string NormalizeExtension(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return string.Empty;

            var trimmed = fileName!.Trim();
            var dot = trimmed.LastIndexOf('.');
            if (dot < 0 || dot == trimmed.Length - 1)
                return string.Empty;

            return trimmed.Substring(dot + 1).Trim().ToLowerInvariant();
        }

        // Human readable category for a received file so the conversation can
        // announce "Word document, report.docx" instead of only the name.
        public static string DescribeFileType(string? fileName)
        {
            var extension = NormalizeExtension(fileName);
            switch (extension)
            {
                case "doc":
                case "docx":
                case "rtf":
                    return LocalizationService.Translate(LocalizationService.Mark("Word document"));
                case "xls":
                case "xlsx":
                case "xlxs":
                case "csv":
                    return LocalizationService.Translate(LocalizationService.Mark("Excel spreadsheet"));
                case "ppt":
                case "pptx":
                    return LocalizationService.Translate(LocalizationService.Mark("PowerPoint presentation"));
                case "pdf":
                    return LocalizationService.Translate(LocalizationService.Mark("PDF document"));
                case "json":
                    return LocalizationService.Translate(LocalizationService.Mark("JSON file"));
                case "txt":
                case "md":
                    return LocalizationService.Translate(LocalizationService.Mark("Text document"));
                case "xml":
                case "html":
                case "htm":
                    return LocalizationService.Translate(LocalizationService.Mark("Web document"));
                case "png":
                case "jfif":
                case "ico":
                case "jpeg":
                case "jpg":
                case "gif":
                case "bmp":
                case "webp":
                case "tif":
                case "tiff":
                case "svg":
                case "heic":
                    return LocalizationService.Translate(LocalizationService.Mark("Photo"));
                case "wav":
                case "mp3":
                case "m4a":
                case "ogg":
                case "oga":
                case "flac":
                case "flag":
                case "aac":
                case "opus":
                case "wma":
                case "aiff":
                case "aif":
                    return LocalizationService.Translate(LocalizationService.Mark("Audio"));
                case "mp4":
                case "m4v":
                case "mkv":
                case "avi":
                case "mov":
                case "webm":
                case "wmv":
                case "flv":
                case "mpeg":
                case "mpg":
                case "3gp":
                case "ts":
                    return LocalizationService.Translate(LocalizationService.Mark("Video"));
                case "exe":
                    return LocalizationService.Translate(LocalizationService.Mark("Application"));
                case "zip":
                case "rar":
                case "7z":
                case "tar":
                case "gz":
                    return LocalizationService.Translate(LocalizationService.Mark("Archive"));
                default:
                    return LocalizationService.Translate(LocalizationService.Mark("File"));
            }
        }

        // File picker patterns. SDL uses semicolon separated extensions, Eto and
        // WinForms use dotted, comma separated extensions.
        public static string BuildOpenFilePattern(bool dotted)
        {
            var parts = new string[SupportedExtensions.Length];
            for (var i = 0; i < SupportedExtensions.Length; i++)
                parts[i] = dotted ? "." + SupportedExtensions[i] : SupportedExtensions[i];
            return string.Join(dotted ? "," : ";", parts);
        }

        public static string NormalizeReplyPreview(string? text, string fallback)
        {
            var value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
                value = fallback ?? string.Empty;
            if (value.Length > MaxReplyPreviewLength)
                value = value.Substring(0, MaxReplyPreviewLength);
            return value;
        }

        // A stable, human readable description of an attachment used by both
        // conversation lines and confirmation dialogs.
        public static string DescribeAttachment(SideMessageKind kind, string? fileName)
        {
            if (!string.IsNullOrWhiteSpace(fileName))
                return fileName!.Trim();

            return kind == SideMessageKind.Voice
                ? LocalizationService.Translate(LocalizationService.Mark("Voice message"))
                : LocalizationService.Translate(LocalizationService.Mark("Attachment"));
        }

        public static string FormatByteSize(uint bytes)
        {
            if (bytes >= 1024u * 1024u)
            {
                var megabytes = bytes / (1024d * 1024d);
                return LocalizationService.Format(
                    LocalizationService.Mark("{0} megabytes"),
                    megabytes.ToString("0.#", CultureInfo.InvariantCulture));
            }

            if (bytes >= 1024u)
            {
                var kilobytes = bytes / 1024d;
                return LocalizationService.Format(
                    LocalizationService.Mark("{0} kilobytes"),
                    kilobytes.ToString("0.#", CultureInfo.InvariantCulture));
            }

            return LocalizationService.Format(
                LocalizationService.Mark("{0} bytes"),
                bytes.ToString(CultureInfo.InvariantCulture));
        }
    }
}
