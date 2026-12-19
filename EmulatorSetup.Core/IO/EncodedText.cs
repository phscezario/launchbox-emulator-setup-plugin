using System;
using System.IO;
using System.Text;

namespace EmulatorSetup.Core.IO
{
    /// <summary>
    /// A text file snapshot that remembers how the file was encoded (BOM and
    /// encoding) so a patched file is written back with the exact same encoding.
    /// Existing files outside the UTF-8/UTF-16/ANSI families are never rewritten.
    /// </summary>
    public sealed class EncodedText
    {
        private static readonly Encoding Utf8Strict = new UTF8Encoding(false, true);
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly Encoding Utf16LeNoBom = new UnicodeEncoding(false, false, false);
        private static readonly Encoding Utf16BeNoBom = new UnicodeEncoding(true, false, false);
        private static readonly Encoding Utf32LeNoBom = new UTF32Encoding(false, false, false);
        private static readonly Encoding Utf32BeNoBom = new UTF32Encoding(true, false, false);

        public string Text { get; private set; }
        public Encoding Encoding { get; }
        public bool HasBom { get; }

        public EncodedText(string text, Encoding encoding, bool hasBom)
        {
            Text = text ?? string.Empty;
            Encoding = encoding ?? Utf8NoBom;
            HasBom = hasBom;
        }

        public EncodedText WithText(string text) => new EncodedText(text, Encoding, HasBom);

        public byte[] ToBytes()
        {
            var body = Encoding.GetBytes(Text);
            if (!HasBom)
            {
                return body;
            }

            var preamble = Encoding.GetPreamble();
            var result = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
            return result;
        }

        public static EncodedText Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            return Decode(bytes);
        }

        public static EncodedText Decode(byte[] bytes)
        {
            bytes = bytes ?? Array.Empty<byte>();

            if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
            {
                return new EncodedText(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), new UTF8Encoding(true), true);
            }

            if (StartsWith(bytes, 0xFF, 0xFE, 0x00, 0x00))
            {
                return new EncodedText(Utf32LeNoBom.GetString(bytes, 4, bytes.Length - 4), new UTF32Encoding(false, true), true);
            }

            if (StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF))
            {
                return new EncodedText(Utf32BeNoBom.GetString(bytes, 4, bytes.Length - 4), new UTF32Encoding(true, true), true);
            }

            if (StartsWith(bytes, 0xFF, 0xFE))
            {
                return new EncodedText(Utf16LeNoBom.GetString(bytes, 2, bytes.Length - 2), new UnicodeEncoding(false, true), true);
            }

            if (StartsWith(bytes, 0xFE, 0xFF))
            {
                return new EncodedText(Utf16BeNoBom.GetString(bytes, 2, bytes.Length - 2), new UnicodeEncoding(true, true), true);
            }

            // No BOM: UTF-8 when the bytes are valid UTF-8, otherwise Windows-1252
            // (the ANSI code page of pt-BR Windows, where the legacy configs came from).
            try
            {
                var text = Utf8Strict.GetString(bytes);
                return new EncodedText(text, Utf8NoBom, false);
            }
            catch
            {
                Encoding ansi;
                try
                {
                    ansi = Encoding.GetEncoding(1252);
                }
                catch
                {
                    ansi = Encoding.Default;
                }

                return new EncodedText(ansi.GetString(bytes), ansi, false);
            }
        }

        private static bool StartsWith(byte[] bytes, params byte[] prefix)
        {
            if (bytes.Length < prefix.Length)
            {
                return false;
            }

            for (var i = 0; i < prefix.Length; i++)
            {
                if (bytes[i] != prefix[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
