using System.Text.RegularExpressions;

namespace Satori.AppServices.Services.CommentParsing;

public partial class PullRequestComment : Comment
{
    [GeneratedRegex(@"^(?:PR#|!)(?'id'\d+)(?:\s+.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PullRequestCommentRegex();

    [GeneratedRegex(@"^(?:PR#|!)\d+\s+(?'project'.+?)/(?'repository'\S+)(?:\s+(?'title'.*))?$", RegexOptions.IgnoreCase)]
    private static partial Regex PullRequestMetadataRegex();

    public int Id { get; }
    public string Project { get; }
    public string RepositoryName { get; }
    public string Title { get; }

    public new static PullRequestComment? FromVisitor(string text)
    {
        var match = PullRequestCommentRegex().Match(text);
        return !match.Success ? null 
            : new PullRequestComment(text, int.Parse(match.Groups["id"].Value));
    }

    private PullRequestComment(string text, int id) : base(CommentType.PullRequest, text)
    {
        Id = id;
        var metadata = PullRequestMetadataRegex().Match(text);
        Project = metadata.Groups["project"].Value.Trim();
        RepositoryName = metadata.Groups["repository"].Value;
        Title = metadata.Groups["title"].Value.Trim();
    }
}
