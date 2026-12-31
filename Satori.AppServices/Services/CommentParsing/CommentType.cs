using Satori.AppServices.ViewModels.DailyStandUps;

namespace Satori.AppServices.Services.CommentParsing;

public class CommentType : IComparable<CommentType>
{
    private CommentType()
    {
        _all.Add(this);
    }

    #region All

    private static readonly List<CommentType> _all = [];
    public static IEnumerable<CommentType> All() => _all;

    #endregion

    #region Members

    public static readonly CommentType WorkItem = new();
    public static readonly CommentType PullRequest = new();
    public static readonly CommentType Other = new();
    public static readonly CommentType Accomplishment = new();
    public static readonly CommentType Impediment = new();
    public static readonly CommentType Learning = new();

    public static readonly CommentType[] ScrumTypes = [
        Accomplishment, 
        Impediment, 
        Learning,
    ];

    #endregion

    #region To/From String

    private static readonly Dictionary<CommentType, string> ToStringMap = new()
    {
        { Other, nameof(Other) },
        { Accomplishment, nameof(Accomplishment) },
        { Impediment, nameof(Impediment) },
        { Learning, nameof(Learning) },
        { WorkItem, nameof(WorkItem) },
        { PullRequest, nameof(PullRequest) }
    };

    public override string ToString() => ToStringMap[this];

    #endregion

    #region Icon

    private static readonly Dictionary<CommentType, string> IconMap = new()
    {
        { Other, "📝" },
        { Accomplishment, "🏆" },
        { Impediment, "🧱" },
        { Learning, "🧠" },
        { WorkItem, "#" },
        { PullRequest, "!" },  //TODO: Review on stage 3.  Maybe ! or 🪣 might be better
    };

    public string Icon => IconMap[this];

    #endregion Icon

    #region PlaceholderText

    private static readonly Dictionary<CommentType, string> PlaceholderTextMap = new()
    {
        { Other, "Describe the subtask worked on" },
        { Accomplishment, "Achievements, decisions made, documentation added" },
        { Impediment, "Blockers, either needing help or speed bumps already resolved" },
        {
            Learning,
            "Today I Learned.  Like accomplishments but you're smarter.  Share with the team to make them smarter too or help identify training gaps"
        },
        { WorkItem, "12345" },
        { PullRequest, "12345" }
    };

    public string PlaceholderText => PlaceholderTextMap[this];

    #endregion PlaceholderText

    #region Add Button Label

    private static readonly Dictionary<CommentType, string> AddButtonLabelMap = new()
    {
        { Other, "General Comment" },
        { Accomplishment, "Accomplishment" },
        { Impediment, "Impediment" },
        { Learning, "Today I Learned" },
        { WorkItem, "Azure DevOps Work Item" },
        { PullRequest, "Pull Request" }
    };

    public string AddButtonLabel => AddButtonLabelMap[this];

    #endregion Add Button Label

    #region GetComment

    private static readonly Dictionary<CommentType, Func<TimeEntry, string?>> GetCommentMap = new()
    {
        { Other, entry => entry.OtherComments },
        { Accomplishment, entry => entry.Accomplishments },
        { Impediment, entry => entry.Impediments },
        { Learning, entry => entry.Learnings },
        { WorkItem, entry => entry.Task?.ToKimaiDescription() },
        { PullRequest, _ => null }
    };

    public string? GetComment(TimeEntry? entry) => entry == null ? null : GetCommentMap[this](entry);

    #endregion PlaceholderText

    
    #region Cast to/from Underlying Type

    private static readonly Dictionary<CommentType, int> UnderlyingMap = new()
    {
        {WorkItem, 0},
        {PullRequest, 1},
        {Other, 2},
        {Accomplishment, 3},
        {Impediment, 4},
        {Learning, 5},
    };

    public static implicit operator int(CommentType value) => UnderlyingMap[value];
    public static explicit operator CommentType(int value)
    {
        var result = All().FirstOrDefault(x => (int) x == value);
        if (result != null) return result;

        throw new InvalidCastException($"The value {value} is not a valid {nameof(CommentType)}");
    }

    #endregion

    #region IComparable

    public int CompareTo(CommentType? other)
    {
        if (other == null)
        {
            return 1;
        }

        var results = new[]
        {
            ((int) this).CompareTo((int) other)
        };
        return results
            .SkipWhile(diff => diff == 0)
            .FirstOrDefault();
    }

    public static bool operator <(CommentType lhs, CommentType rhs) => lhs.CompareTo(rhs) < 0;
    public static bool operator <=(CommentType lhs, CommentType rhs) => lhs.CompareTo(rhs) <= 0;
    public static bool operator >(CommentType lhs, CommentType rhs) => lhs.CompareTo(rhs) > 0;
    public static bool operator >=(CommentType lhs, CommentType rhs) => lhs.CompareTo(rhs) >= 0;

    #endregion
}