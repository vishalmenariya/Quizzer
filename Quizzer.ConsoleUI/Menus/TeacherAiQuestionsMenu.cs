using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Enums;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherAiQuestionsMenu
{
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

    public Task ShowAsync(User teacher)
    {
        return MenuRunner.RunSafeAsync(() => GenerateAndReviewFlowAsync(teacher));
    }

    private async Task GenerateAndReviewFlowAsync(User teacher)
    {
        ConsoleOutput.PrintFormHeader($"GENERATE QUESTIONS WITH AI - {teacher.Name}");

        var test = await SelectEditableTestAsync(teacher);
        if (test is null)
            return;

        var topic = await SelectTopicAsync();
        if (topic is null)
            return;

        var difficulty = ReadDifficulty();
        var count = ConsolePrompt.ReadIndexInRange(
            $"Number of questions (1-{GenerateQuestionsRequest.MaxQuestionCount})",
            1,
            GenerateQuestionsRequest.MaxQuestionCount);
        var points = ConsolePrompt.ReadPositiveDecimal("Points per question (e.g. 1 or 2.5)");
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

        ConsoleOutput.PrintInfo($"Generating {count} {difficulty} question(s) for '{topic.Name}'...");
        var drafts = await _aiService.GenerateDraftsAsync(teacher.Id, request);

        PrintDrafts(drafts, topic.Name, points);
        var selectedDrafts = SelectDraftsToSave(drafts);
        if (selectedDrafts is null || selectedDrafts.Count == 0)
        {
            ConsoleOutput.PrintInfo("Drafts discarded. Nothing was saved.");
            return;
        }

        var saveRequest = new SaveAiQuestionsRequest
        {
            TestId = test.Id,
            TopicId = topic.Id,
            PointsPerQuestion = points,
            Drafts = selectedDrafts
        };

        var savedQuestions = await _aiService.SaveDraftsAsync(teacher.Id, saveRequest);
        ConsoleOutput.PrintSuccess($"Saved {savedQuestions.Count} AI-generated question(s) to '{test.Title}'.");
    }

    private async Task<Test?> SelectEditableTestAsync(User teacher)
    {
        var allTests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        var now = _clock.UtcNow;
        var editableTests = allTests
            .Where(test => !test.IsArchived && !test.Schedule.HasStarted(now))
            .ToList();

        if (editableTests.Count == 0)
        {
            ConsoleOutput.PrintInfo("You have no upcoming, non-archived tests available for new questions.");
            return null;
        }

        Console.WriteLine("Upcoming Tests:");
        return ConsolePrompt.SelectOrCancel(
            editableTests,
            "Test",
            (test, rowNumber) => Console.WriteLine(
                $"{rowNumber}. {test.Title} | Starts: {ConsoleFormat.FormatLocalDateTime(test.Schedule.StartTimeUtc)} | {test.Questions.Count} Qs"));
    }

    private async Task<Topic?> SelectTopicAsync()
    {
        var topics = await _testService.GetTopicsAsync();
        if (topics.Count == 0)
        {
            ConsoleOutput.PrintError("No topics found. Create a topic first under 'Manage Tests & Manual Questions'.");
            return null;
        }

        Console.WriteLine("Topics:");
        return ConsolePrompt.SelectOrCancel(
            topics,
            "Topic",
            (topic, rowNumber) => Console.WriteLine($"{rowNumber}. {topic.Name}"));
    }

    private static QuestionDifficulty ReadDifficulty()
    {
        Console.WriteLine("Difficulty:");
        Console.WriteLine("1. Easy");
        Console.WriteLine("2. Medium");
        Console.WriteLine("3. Hard");

        var choice = ConsolePrompt.ReadIndexInRange("Difficulty number", 1, 3);
        return (QuestionDifficulty)choice;
    }

    private static string? ReadOptionalFocusArea()
    {
        while (true)
        {
            var focusArea = ConsoleInput.ReadOptionalTrimmed(
                $"Focus area / subtopics (optional, Enter to skip, max {GenerateQuestionsRequest.MaxFocusAreaLength} chars)");

            if (focusArea is null || focusArea.Length <= GenerateQuestionsRequest.MaxFocusAreaLength)
                return focusArea;

            ConsoleOutput.PrintError(
                $"Focus area cannot exceed {GenerateQuestionsRequest.MaxFocusAreaLength} characters.");
        }
    }

    private static void PrintDrafts(
        IReadOnlyList<GeneratedQuestionDraft> drafts,
        string topicName,
        decimal points)
    {
        ConsoleOutput.PrintHeader($"PREVIEW: {drafts.Count} GENERATED DRAFT(S) ({topicName}, {points:0.##} pts each)");
        for (var i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            Console.WriteLine($"{i + 1}. [AI] {draft.QuestionText}");
            foreach (var option in draft.Options)
            {
                var correctMarker = option.IsCorrect ? "[*]" : "[ ]";
                Console.WriteLine($"   {correctMarker} {option.Text}");
            }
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

        var decision = ConsolePrompt.ReadIndexInRange("Choice", 1, 3);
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
            var selectionInput = ConsoleInput.ReadRequired($"Draft numbers to save (e.g. 1, 3; range 1-{drafts.Count})");
            if (TryParseDraftIndices(selectionInput, drafts.Count, out var indices))
                return indices.Select(index => drafts[index]).ToList();

            ConsoleOutput.PrintError($"Enter valid whole numbers between 1 and {drafts.Count}, separated by commas.");
        }
    }

    private static bool TryParseDraftIndices(string rawInput, int maxCount, out SortedSet<int> indices)
    {
        indices = new SortedSet<int>();
        var tokens = rawInput.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
            return false;

        foreach (var token in tokens)
        {
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var draftNumber)
                || draftNumber < 1 || draftNumber > maxCount)
            {
                return false;
            }

            indices.Add(draftNumber - 1);
        }

        return true;
    }
}