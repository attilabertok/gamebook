namespace Gamebook.Domain.Foundation;

public static class WarningSuppression
{
    public const string Category = "StyleCop.CSharp.LayoutRules";
    public const string Reason = "New syntax.";

    public static class Rule
    {
        public const string Sa1500 = "SA1500:Braces for multi-line statements should not share line";
        public const string Sa1513 = "SA1513:Closing brace should be followed by blank line";
    }
}
