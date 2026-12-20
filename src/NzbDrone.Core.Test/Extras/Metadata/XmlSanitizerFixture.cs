using System.IO;
using System.Xml;
using System.Xml.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Extras.Metadata;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Extras.Metadata
{
    [TestFixture]
    public class XmlSanitizerFixture : TestBase
    {
        // Cases with unpaired surrogates can't be [TestCase] arguments: attribute arguments are stored
        // as UTF-8 in the assembly, and the compiler silently replaces unpaired surrogates with U+FFFD.
        private static readonly object[] UnpairedSurrogateCases =
        {
            new TestCaseData("a\uD83Cb", "ab").SetArgDisplayNames("lone high surrogate"),
            new TestCaseData("a\uDFACb", "ab").SetArgDisplayNames("lone low surrogate"),
            new TestCaseData("a\uDFAC\uD83Cb", "ab").SetArgDisplayNames("reversed pair"),
            new TestCaseData("a\uD83C", "a").SetArgDisplayNames("high surrogate at the end"),
            new TestCaseData("\uD83C\uD83C\uDFAC", "\uD83C\uDFAC").SetArgDisplayNames("valid pair after lone high"),
            new TestCaseData("\uD83C\uDFAC\uDFAC", "\uD83C\uDFAC").SetArgDisplayNames("valid pair before lone low"),
            new TestCaseData("\uDFAC\uD83C\uDFAC\uD83C", "\uD83C\uDFAC").SetArgDisplayNames("valid pair between lone surrogates"),
            new TestCaseData("a\uD83C\u0003\uDFACb", "ab").SetArgDisplayNames("halves separated by a removed character aren't joined")
        };

        [TestCase("abc", "abc")]
        [TestCase("a\u0000b", "ab")]
        [TestCase("a\u0003b", "ab")]
        [TestCase("a\u0007b", "ab")]
        [TestCase("a\u000Bb", "ab")]
        [TestCase("\u0003ab\u0003", "ab")]
        [TestCase("a\uFFFE\uFFFFb", "ab")]
        [TestCase(" \u0003 ", "  ")]
        [TestCase("a\r\n\tb\u0007\n", "a\r\n\tb\n")]
        [TestCase("<a> & \"b\"\u0003", "<a> & \"b\"")]
        [TestCase("&amp; &#x3;\u0003", "&amp; &#x3;")] // entity-like text stays literal
        [TestCase("é東Ω\u0001", "é東Ω")]
        [TestCase("\u05E9\u200F\u0002", "\u05E9\u200F")] // Hebrew letter + right-to-left mark
        [TestCase("🎬\u0003👍", "🎬👍")]
        [TestCase("\uD800\uDC00\u0000\uDBFF\uDFFF", "\uD800\uDC00\uDBFF\uDFFF")] // U+10000 and U+10FFFF
        [TestCase("\u007F\u009F\uD7FF\uE000\uFFFD\u0003", "\u007F\u009F\uD7FF\uE000\uFFFD")] // unusual but allowed, range edges
        [TestCaseSource(nameof(UnpairedSurrogateCases))]
        public void should_remove_only_invalid_xml_characters(string input, string expected)
        {
            XmlSanitizer.RemoveInvalidXmlChars(input).Should().Be(expected);

            var details = new XElement("episodedetails",
                new XAttribute("note", input),
                new XElement("plot", input),
                new XElement("outline", new XCData(input)),
                new XElement("actor",
                    new XElement("name", new XAttribute("role", input), input)));

            details.RemoveInvalidXmlChars();

            var doc = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), details);

            using var sw = new StringWriter();
            using (var xw = XmlWriter.Create(sw, new XmlWriterSettings { Indent = true }))
            {
                doc.Save(xw);
            }

            var root = XDocument.Parse(sw.ToString(), LoadOptions.PreserveWhitespace).Root;
            var name = root.Element("actor").Element("name");

            // XmlWriter escapes tab/CR/LF in attributes, so they round-trip unchanged. In element
            // content the parser normalizes CR/CRLF to LF, which is standard XML behaviour.
            root.Attribute("note").Value.Should().Be(expected);
            name.Attribute("role").Value.Should().Be(expected);
            root.Element("plot").Value.Should().Be(NormalizeNewlines(expected));
            root.Element("outline").Value.Should().Be(NormalizeNewlines(expected));
            name.Value.Should().Be(NormalizeNewlines(expected));
        }

        [Test]
        public void should_clean_whole_document()
        {
            var doc = new XDocument(new XElement("episodedetails", new XAttribute("note", "a\u0003b"), new XElement("plot", "c\u0003d")));

            doc.RemoveInvalidXmlChars();

            doc.Root.Attribute("note").Value.Should().Be("ab");
            doc.Root.Element("plot").Value.Should().Be("cd");
        }

        [Test]
        public void should_handle_document_without_root()
        {
            var doc = new XDocument();

            doc.RemoveInvalidXmlChars();

            doc.Root.Should().BeNull();
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_handle_null_or_empty(string input)
        {
            XmlSanitizer.RemoveInvalidXmlChars(input).Should().Be(input);
        }

        [Test]
        public void should_return_same_instance_when_nothing_to_remove()
        {
            var input = "Nothing to clean";

            XmlSanitizer.RemoveInvalidXmlChars(input).Should().BeSameAs(input);
        }

        [Test]
        public void unsanitized_document_should_fail_to_save()
        {
            var doc = new XDocument(new XElement("episodedetails", new XElement("plot", "Bad\u0007")));

            using var sw = new StringWriter();
            using var xw = XmlWriter.Create(sw);

            Assert.Throws<System.ArgumentException>(() => doc.Save(xw));
        }

        private static string NormalizeNewlines(string value)
        {
            return value.Replace("\r\n", "\n").Replace("\r", "\n");
        }
    }
}
