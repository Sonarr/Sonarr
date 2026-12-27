namespace NzbDrone.Core.CustomFormats
{
    public class IndexerSpecification : RegexSpecificationBase
    {
        public override int Order => 1;
        public override string ImplementationName => "Indexer";
        public override string InfoLink => "https://wiki.servarr.com/sonarr/settings#custom-formats-2";

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            return MatchString(input.Indexer);
        }
    }
}
