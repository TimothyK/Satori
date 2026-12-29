using Satori.AppServices.Services.CommentParsing;
using Shouldly;

namespace Satori.AppServices.Tests.CommentParsing;

[TestClass]
public class PullRequestCommentTests
{
    [TestMethod]
    [DataRow("PR#1234", 1234)]
    [DataRow("pr#5678", 5678)]
    [DataRow("!9012", 9012)]
    [DataRow("!3456 ProjectName/RepoName Pull Request title", 3456)]
    [DataRow("PR#2468 ProjectName/RepoName Pull Request title", 2468)]
    public void FromVisitor_RecognizesPullRequestId(string text, int expectedId)
    {
        var actual = PullRequestComment.FromVisitor(text);

        actual.ShouldNotBeNull();
        actual.Id.ShouldBe(expectedId);
        actual.Type.ShouldBe(CommentType.PullRequest);
        actual.Text.ShouldBe(text);
    }

    [TestMethod]
    [DataRow("PR#1234suffix")]
    [DataRow("D#1234")]
    [DataRow("PR#")]
    public void FromVisitor_RejectsInvalidPullRequestLine(string text)
    {
        PullRequestComment.FromVisitor(text).ShouldBeNull();
    }
}
