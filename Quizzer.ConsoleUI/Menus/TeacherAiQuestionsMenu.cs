using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherAiQuestionsMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

    private readonly IAiQuestionService _aiService;
    private readonly ITeacherTestService _testService;
    private readonly IClock _clock;

    public TeacherAiQuestionsMenu(
        IAiQuestionService aiService,
        ITeacherTestService testService,
        IClock clock)
    {
        _aiService = aiService;
        _testService = testService;
        _clock = clock;
    }

    public async Task ShowAsync(User teacher)
    {
        try
        {
            await GenerateAndReviewFlowAsync(teacher);
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
        }

        ConsolePrompt.Pause();
    }

    private async Task GenerateAndReviewFlowAsync(User teacher)
    {
        ConsolePrompt.PrintHeader($"GENERATE QUESTIONS WITH AI - {teacher.Name}");
        ConsolePrompt.PrintCancelHint();

        var test = await SelectEditableTestAsync(teacher);
        if (test is null)
            return;

        var topic = await SelectTopicAsync();
        if (topic is null)
            return;

        var difficulty = ReadDifficulty();
        var count = ReadIndexInRange(
            $"Number of questions (1-{GenerateQuestionsRequest.MaxQuestionCount})",
            1,
            GenerateQuestionsRequest.MaxQuestionCount);
        var points = ReadPositiveDecimal("Points per question (e.g. 1 or 2.5)");
        var focusArea = ReadOptionalFocusArea();

        var request = new GenerateQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            Difficulty = difficulty,
            Count = count,
            PointsPerQuestion = points,
            FocusArea = focusArea
        };

        ConsolePrompt.PrintInfo($"Generating {count} {difficulty} question(s) for '{topic.Name}'...");
        var drafts = await _aiService.GenerateDraftsAsync(teacher.Id, request);

        PrintDrafts(drafts, topic.Name, points);
        var selectedDrafts = SelectDraftsToSave(drafts);
        if (selectedDrafts is null || selectedDrafts.Count == 0)
        {
            ConsolePrompt.PrintInfo("Drafts discarded. Nothing was saved.");
            return;
        }

        var saveRequest = new SaveAiQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            PointsPerQuestion = points,
            Drafts = selectedDrafts
        };

        var saved = await _aiService.SaveDraftsAsync(teacher.Id, saveRequest);
        ConsolePrompt.PrintSuccess($"Saved {saved.Count} AI-generated question(s) to '{test.Title}'.");
    }

    private async Task<Test?> SelectEditableTestAsync(User teacher)
    {
        var allTests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        var now = _clock.UtcNow;
        var editable = allTests
            .Where(t => !t.IsArchived && !t.Schedule.HasStarted(now))
            .ToList();

        if (editable.Count == 0)
        {
            ConsolePrompt.PrintInfo("You have no upcoming, non-archived tests available for new questions.");
            return null;
        }

        Console.WriteLine("Upcoming Tests:");
        for (var i = 0; i < editable.Count; i++)
        {
            var t = editable[i];
            var startLocal = t.Schedule.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"{i + 1}. {t.Title} | Starts: {startLocal} | {t.Questions.Count} Qs");
        }

        var index = ReadIndexInRange("Test number (0 to cancel)", 0, editable.Count);
        return index == 0 ? null : editable[index - 1];
    }

    private async Task<Topic?> SelectTopicAsync()
    {
        var topics = await _testService.GetTopicsAsync();
        if (topics.Count == 0)
        {
            ConsolePrompt.PrintError("No topics found. Create a topic first under 'Manage Tests & Manual Questions'.");
            return null;
        }

        Console.WriteLine("Topics:");
        for (var i = 0; i < topics.Count; i++)
            Console.WriteLine($"{i + 1}. {topics[i].Name}");

        var index = ReadIndexInRange("Topic number (0 to cancel)", 0, topics.Count);
        return index == 0 ? null : topics[index - 1];
    }

    private static QuestionDifficulty ReadDifficulty()
    {
        Console.WriteLine("Difficulty:");
        Console.WriteLine("1. Easy");
        Console.WriteLine("2. Medium");
        Console.WriteLine("3. Hard");

        var choice = ReadIndexInRange("Difficulty number", 1, 3);
        return (QuestionDifficulty)choice;
    }

    private static string? ReadOptionalFocusArea()
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadLine(
                $"Focus area / subtopics (optional, Enter to skip, max {GenerateQuestionsRequest.MaxFocusAreaLength} chars)");
            ConsolePrompt.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return null;

            var trimmed = raw.Trim();
            if (trimmed.Length <= GenerateQuestionsRequest.MaxFocusAreaLength)
                return trimmed;

            ConsolePrompt.PrintError(
                $"Focus area cannot exceed {GenerateQuestionsRequest.MaxFocusAreaLength} characters.");
        }
    }

    private static IReadOnlyList<GeneratedQuestionDraft>? SelectDraftsToSave(
        IReadOnlyList<GeneratedQuestionDraft> drafts)
    {
        Console.WriteLine();
        Console.WriteLine("Review decision:");
        Console.WriteLine("1. Save All Drafts");
        Console.WriteLine("2. Select Specific Draft Numbers to Save");
        Console.WriteLine("3. Discard All");

        var decision = ReadIndexInRange("Choice", 1, 3);
        return decision switch
        {
            1 => drafts,
            2 => ReadSelectedDrafts(drafts),
            _ => null
        };
    }

    private static IReadOnlyList<GeneratedQuestionDraft> ReadSelectedDrafts(
        IReadOnlyList<GeneratedQuestionDraft> drafts)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired($"Draft numbers to save (e.g. 1, 3; range 1-{drafts.Count})");
            var tokens = raw.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var indices = new SortedSet<int>();
            var allValid = tokens.Length > 0;

            foreach (var token in tokens)
            {
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
                    && num >= 1 && num <= drafts.Count)
                {
                    indices.Add(num - 1);
                }
                else
                {
                    allValid = false;
                    break;
                }
            }

            if (allValid)
                return indices.Select(i => drafts[i]).ToList();

            ConsolePrompt.PrintError($"Enter valid whole numbers between 1 and {drafts.Count}, separated by commas.");
        }
    }

    private static void PrintDrafts(
        IReadOnlyList<GeneratedQuestionDraft> drafts,
        string topicName,
        decimal points)
    {
        ConsolePrompt.PrintHeader($"PREVIEW: {drafts.Count} GENERATED DRAFT(S) ({topicName}, {points:0.##} pts each)");
        for (var i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            Console.WriteLine($"{i + 1}. [AI] {draft.QuestionText}");
            foreach (var opt in draft.Options)
            {
                var marker = opt.IsCorrect ? "[*]" : "[ ]";
                Console.WriteLine($"   {marker} {opt.Text}");
            }
        }
    }

    private static int ReadIndexInRange(string label, int min, int max)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired(label);
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max)
            {
                return value;
            }

            ConsolePrompt.PrintError($"Enter a whole number between {min} and {max}.");
        }
    }

    private static decimal ReadPositiveDecimal(string label)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired(label);
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value > 0)
                return value;

            ConsolePrompt.PrintError("Enter a number greater than 0.");
        }
    }
}