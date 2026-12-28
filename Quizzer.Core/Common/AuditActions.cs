namespace Quizzer.Core.Common;

public static class AuditActions
{
    // Seeding & Auth
    public const string AdminSeeded = "ADMIN_SEEDED";
    public const string UserRegistered = "USER_REGISTERED";
    public const string UserLoggedIn = "USER_LOGGED_IN";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string ProfileUpdated = "PROFILE_UPDATED";

    // Topics, Tests & Questions
    public const string TopicCreated = "TOPIC_CREATED";
    public const string TestCreated = "TEST_CREATED";
    public const string TestUpdated = "TEST_UPDATED";
    public const string TestRescheduled = "TEST_RESCHEDULED";
    public const string TestArchived = "TEST_ARCHIVED";
    public const string QuestionAdded = "QUESTION_ADDED";
    public const string QuestionUpdated = "QUESTION_UPDATED";
    public const string QuestionRemoved = "QUESTION_REMOVED";

    // Attempts
    public const string AttemptStarted = "ATTEMPT_STARTED";
    public const string AttemptSubmitted = "ATTEMPT_SUBMITTED";
    public const string AttemptAutoSubmitted = "ATTEMPT_AUTO_SUBMITTED";

    // Admin User Management
    public const string UserCreatedByAdmin = "USER_CREATED_BY_ADMIN";
    public const string UserRoleChanged = "USER_ROLE_CHANGED";
    public const string UserActivated = "USER_ACTIVATED";
    public const string UserDeactivated = "USER_DEACTIVATED";

    // AI Question Generation
    public const string AiQuestionsGenerated = "AI_QUESTIONS_GENERATED";

    public static readonly IReadOnlyList<string> Known = new[]
    {
        AdminSeeded,
        UserRegistered,
        UserLoggedIn,
        PasswordChanged,
        ProfileUpdated,
        TopicCreated,
        TestCreated,
        TestUpdated,
        TestRescheduled,
        TestArchived,
        QuestionAdded,
        QuestionUpdated,
        QuestionRemoved,
        AttemptStarted,
        AttemptSubmitted,
        AttemptAutoSubmitted,
        UserCreatedByAdmin,
        UserRoleChanged,
        UserActivated,
        UserDeactivated,
        AiQuestionsGenerated
    };
}