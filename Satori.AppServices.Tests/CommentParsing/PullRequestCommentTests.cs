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
    [DataRow("PR#123 Project Name/Repo Title with spaces", "Project Name", "Repo", "Title with spaces")]
    [DataRow("!123 Project/Repo Title", "Project", "Repo", "Title")]
    [DataRow("PR#123 Project/Repo", "Project", "Repo", "")]
    [DataRow("PR#123", "", "", "")]
    [DataRow("PR#123 custom message", "", "", "")]
    public void FromVisitor_ParsesOptionalMetadata(string text, string project, string repository, string title)
    {
        var actual = PullRequestComment.FromVisitor(text);

        actual.ShouldNotBeNull();
        actual.Project.ShouldBe(project);
        actual.RepositoryName.ShouldBe(repository);
        actual.Title.ShouldBe(title);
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
