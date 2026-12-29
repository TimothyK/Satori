using System.Text.RegularExpressions;

namespace Satori.AppServices.Services.CommentParsing;

public partial class PullRequestComment : Comment
{
    [GeneratedRegex(@"^(?:PR#|!)(?'id'\d+)(?:\s+.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PullRequestCommentRegex();

    public int Id { get; }

    public new static PullRequestComment? FromVisitor(string text)
    {
        var match = PullRequestCommentRegex().Match(text);
        return !match.Success ? null 
            : new PullRequestComment(text, int.Parse(match.Groups["id"].Value));
    }

    private PullRequestComment(string text, int id) : base(CommentType.PullRequest, text)
    {
        Id = id;
    }
}
