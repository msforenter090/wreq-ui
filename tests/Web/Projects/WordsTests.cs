using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class WordsTests
{
    [Theory]
    [InlineData("requirement", "Requirement")]
    [InlineData("acceptanceCriterion", "Acceptance criterion")]
    [InlineData("suspectOnChange", "Suspect on change")]
    [InlineData("usedInUI", "Used in UI")]
    [InlineData("hasAPIKey", "Has API key")]
    [InlineData("step2Test", "Step2 test")]
    public void A_name_becomes_words(string name, string words) => Assert.Equal((words, words), (Words.Of(name), Words.OfLink(name)));

    // The only name that has words of its own (REQ-28).
    [Fact]
    public void Derives_from_is_easier_to_read() => Assert.Equal("Derived from", Words.OfLink("derivesFrom"));
}
