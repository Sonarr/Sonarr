using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace NzbDrone.Core.Extras.Metadata
{
    public static class XmlSanitizer
    {
        // Removes characters that are not allowed in XML 1.0 (control characters,
        // unpaired surrogates, U+FFFE/U+FFFF) while keeping valid surrogate pairs
        // such as emoji or CJK Extension B characters.
        public static string RemoveInvalidXmlChars(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            // sb stays null while every character is valid, so clean text is returned without allocating.
            // At the first invalid character, sb is created with the text before it, and from then on
            // valid characters (and valid surrogate pairs) are appended and invalid ones skipped.
            StringBuilder sb = null;

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];

                if (XmlConvert.IsXmlChar(c))
                {
                    sb?.Append(c);
                    continue;
                }

                if (char.IsHighSurrogate(c) && i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], c))
                {
                    sb?.Append(c).Append(text[i + 1]);
                    i++;
                    continue;
                }

                sb ??= new StringBuilder(text.Length).Append(text, 0, i);
            }

            return sb?.ToString() ?? text;
        }

        // Removes invalid XML characters from the text and attribute values of an element and everything
        // below it, so XmlWriter doesn't throw when metadata (e.g. an episode overview) contains them.
        public static void RemoveInvalidXmlChars(this XElement root)
        {
            foreach (var element in root.DescendantsAndSelf())
            {
                foreach (var attribute in element.Attributes())
                {
                    attribute.Value = RemoveInvalidXmlChars(attribute.Value);
                }

                foreach (var text in element.Nodes().OfType<XText>())
                {
                    text.Value = RemoveInvalidXmlChars(text.Value);
                }
            }
        }

        // Same for a whole document. A document can only hold text and attributes inside its root element.
        public static void RemoveInvalidXmlChars(this XDocument doc)
        {
            doc.Root?.RemoveInvalidXmlChars();
        }
    }
}
