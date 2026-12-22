using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests
{
    [TestFixture]
    public class SeriesTitleNormalizerFixture
    {
        [TestCase("A to Z", 281588, "a to z")]
        public void should_use_precomputed_title(string title, int tvdbId, string expected)
        {
            SeriesTitleNormalizer.Normalize(title, tvdbId).Should().Be(expected);
        }

        [TestCase("2 Broke Girls", "2 broke girls")]
        [TestCase("Archer (2009)", "archer 2009")]
        [TestCase("The Office (US)", "office us")]
        [TestCase("The Mentalist", "mentalist")]
        [TestCase("The Good Wife", "good wife")]
        [TestCase("The Newsroom (2012)", "newsroom 2012")]
        [TestCase("Special Agent Oso", "special agent oso")]
        [TestCase("A.N.T. Farm", "ant farm")]
        [TestCase("A.I.C.O. -Incarnation-", "aico incarnation")]
        [TestCase("A.D. The Bible Continues", "ad the bible continues")]
        [TestCase("A.P. Bio", "ap bio")]
        [TestCase("A-Team", "ateam")]
        [TestCase("The A-Team", "ateam")]
        [TestCase("And Just Like That", "and just like that")]
        public void should_normalize_title(string title, string expected)
        {
            SeriesTitleNormalizer.Normalize(title, 0).Should().Be(expected);
        }

        [TestCase("L'Art du crime", 2, "art du crime")]
        [TestCase("L’Art du crime", 2, "art du crime")]
        [TestCase("Le Bureau des légendes", 2, "bureau des légendes")]
        [TestCase("La Petite Maison dans la prairie", 2, "petite maison dans la prairie")]
        [TestCase("Les Revenants", 2, "revenants")]
        [TestCase("Un village français", 2, "village français")]
        [TestCase("The Office (US)", 2, "office us")]
        [TestCase("Lupin", 2, "lupin")]
        [TestCase("Leo", 2, "leo")]
        [TestCase("La Casa de Papel", 3, "casa de papel")]
        [TestCase("El Ministerio del Tiempo", 3, "ministerio del tiempo")]
        [TestCase("Los Serrano", 3, "serrano")]
        [TestCase("Las chicas del cable", 3, "chicas del cable")]
        [TestCase("Elite", 3, "elite")]
        [TestCase("Die Kaiserin", 4, "kaiserin")]
        [TestCase("Das Boot", 4, "boot")]
        [TestCase("L'amica geniale", 5, "amica geniale")]
        [TestCase("Il commissario Montalbano", 5, "commissario montalbano")]
        [TestCase("I Cesaroni", 5, "cesaroni")]
        [TestCase("De Afspraak", 7, "afspraak")]
        [TestCase("Het huis", 7, "huis")]
        [TestCase("Een jaar op zee", 7, "jaar op zee")]
        [TestCase("Dertigers", 7, "dertigers")]
        [TestCase("O Mecanismo", 18, "mecanismo")]
        [TestCase("Os Maias", 18, "maias")]
        public void should_remove_article_for_language(string title, int languageId, string expected)
        {
            SeriesTitleNormalizer.Normalize(title, 0, (Language)languageId).Should().Be(expected);
        }

        [TestCase("Les Misérables", "les misérables")]
        [TestCase("La Brea", "la brea")]
        [TestCase("Das Boot", "das boot")]
        public void should_not_remove_other_language_articles_for_english(string title, string expected)
        {
            SeriesTitleNormalizer.Normalize(title, 0, Language.English).Should().Be(expected);
        }
    }
}
