using System.Globalization;
using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Exceptions;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherTestMenu
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";
    private const int MaxQuestionTextLength = 1000;
    private const int MaxOptionTextLength = 500;
    private const int MinOptionCount = 2;
    private const int MaxOptionCount = 6;

    private readonly ITeacherTestService _testService;
    private readonly IClock _clock;

    public TeacherTestMenu(ITeacherTestService testService, IClock clock)
    {
        _testService = testService;
        _clock = clock;
    }

    public async Task ShowAsync(User teacher)
    {
        while (true)
        {
            ConsolePrompt.PrintHeader($"MANAGE TESTS & QUESTIONS - {teacher.Name}");
            Console.WriteLine("1. Manage Topics");
            Console.WriteLine("2. Create Test");
            Console.WriteLine("3. View My Tests");
            Console.WriteLine("4. Manage a Test (Questions / Edit / Reschedule / Archive)");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await RunSafeAsync(() => ManageTopicsAsync(teacher));
                    break;
                case "2":
                    await RunSafeAsync(() => CreateTestAsync(teacher));
                    break;
                case "3":
                    await RunSafeAsync(() => ListTestsAsync(teacher));
                    break;
                case "4":
                    await ManageSelectedTestAsync(teacher);
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task ManageTopicsAsync(User teacher)
    {
        ConsolePrompt.PrintHeader("TOPICS");
        var topics = await _testService.GetTopicsAsync();

        if (topics.Count == 0)
            ConsolePrompt.PrintInfo("No topics created yet.");
        else
            PrintTopics(topics);

        Console.WriteLine();
        ConsolePrompt.PrintCancelHint();
        var validName = ConsolePrompt.ReadValidated(
            "New topic name",
            v => InputValidator.ValidateTopicName(v));

        var created = await _testService.CreateTopicAsync(teacher.Id, validName);
        ConsolePrompt.PrintSuccess($"Topic '{created.Name}' created.");
    }

    private async Task CreateTestAsync(User teacher)
    {
        ConsolePrompt.PrintHeader("CREATE TEST");
        ConsolePrompt.PrintCancelHint();

        var metadata = ReadTestMetadata();
        var schedule = ReadTestSchedule();

        var request = new CreateTestRequest(metadata, schedule);
        var test = await _testService.CreateTestAsync(teacher.Id, request);

        ConsolePrompt.PrintSuccess($"Test '{test.Title}' created (ID: {test.Id}).");
    }

    private async Task ListTestsAsync(User teacher)
    {
        ConsolePrompt.PrintHeader("MY TESTS");
        var tests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        if (tests.Count == 0)
        {
            ConsolePrompt.PrintInfo("You have not created any tests yet.");
            return;
        }

        PrintTests(tests);
    }

    private async Task ManageSelectedTestAsync(User teacher)
    {
        var selected = await TrySelectTestAsync(teacher);
        if (selected is null)
            return;

        while (true)
        {
            Test test;
            try
            {
                test = await _testService.GetTestDetailsAsync(actorId: teacher.Id, testId: selected.Id);
            }
            catch (Exception ex) when (ex is DomainException or ArgumentException)
            {
                ConsolePrompt.PrintError(ex.Message);
                ConsolePrompt.Pause();
                return;
            }

            PrintTestSummaryHeader(test);
            Console.WriteLine("1. View Questions & Options");
            Console.WriteLine("2. Add Manual Question");
            Console.WriteLine("3. Update Question Details");
            Console.WriteLine("4. Remove Question");
            Console.WriteLine("5. Edit Test Title / Description");
            Console.WriteLine("6. Reschedule Test");
            Console.WriteLine("7. Archive Test");
            Console.WriteLine("0. Back");

            var choice = ConsolePrompt.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    PrintQuestions(test);
                    ConsolePrompt.Pause();
                    break;
                case "2":
                    await RunSafeAsync(() => AddQuestionAsync(test, teacher));
                    break;
                case "3":
                    await RunSafeAsync(() => UpdateQuestionAsync(test, teacher));
                    break;
                case "4":
                    await RunSafeAsync(() => RemoveQuestionAsync(test, teacher));
                    break;
                case "5":
                    await RunSafeAsync(() => EditTestMetadataAsync(test, teacher));
                    break;
                case "6":
                    await RunSafeAsync(() => RescheduleTestAsync(test, teacher));
                    break;
                case "7":
                    await RunSafeAsync(() => ArchiveTestAsync(test, teacher));
                    break;
                case "0":
                    return;
                default:
                    ConsolePrompt.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task<Test?> TrySelectTestAsync(User teacher)
    {
        IReadOnlyList<Test> tests;
        try
        {
            tests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            ConsolePrompt.PrintError(ex.Message);
            ConsolePrompt.Pause();
            return null;
        }

        if (tests.Count == 0)
        {
            ConsolePrompt.PrintInfo("No tests available. Create a test first.");
            ConsolePrompt.Pause();
            return null;
        }

        ConsolePrompt.PrintHeader("SELECT A TEST");
        PrintTests(tests);
        ConsolePrompt.PrintCancelHint();

        try
        {
            var index = ReadIndexInRange("Test number (0 to cancel)", 0, tests.Count);
            return index == 0 ? null : tests[index - 1];
        }
        catch (InputCancelledException)
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return null;
        }
    }

    private async Task AddQuestionAsync(Test test, User teacher)
    {
        ConsolePrompt.PrintHeader($"ADD QUESTION - {test.Title}");
        ConsolePrompt.PrintCancelHint();

        var topic = await SelectTopicAsync();
        if (topic is null)
            return;

        var questionText = ConsolePrompt.ReadValidated(
            "Question text",
            v => InputValidator.ValidateRequiredText(v, MaxQuestionTextLength, "questionText"));

        var points = ReadPositiveDecimal("Points (e.g. 1 or 2.5)");
        var options = ReadOptions();

        var details = new QuestionDetails(topic.Id, questionText, points);
        var request = new AddManualQuestionRequest(test.Id, details, options);
        var question = await _testService.AddManualQuestionAsync(teacher.Id, request);

        ConsolePrompt.PrintSuccess($"Question added ({question.Points} pts, {question.Options.Count} options).");
    }

    private async Task UpdateQuestionAsync(Test test, User teacher)
    {
        ConsolePrompt.PrintCancelHint();
        var question = SelectQuestion(test);
        if (question is null)
            return;

        ConsolePrompt.PrintHeader("UPDATE QUESTION DETAILS");
        ConsolePrompt.PrintInfo("Press Enter to keep the current value.");

        var topic = await SelectTopicAsync(allowKeepCurrent: true, currentTopicId: question.TopicId);
        if (topic is null)
            return;

        var newText = ReadOptionalValidated(
            $"Question text [{Truncate(question.QuestionText, 40)}]",
            v => InputValidator.ValidateRequiredText(v, MaxQuestionTextLength, "questionText"),
            question.QuestionText);

        var newPoints = ReadOptionalPositiveDecimal($"Points [{question.Points}]", question.Points);

        var details = new QuestionDetails(topic.Id, newText, newPoints);
        var request = new UpdateQuestionRequest(test.Id, question.Id, details);
        await _testService.UpdateQuestionDetailsAsync(teacher.Id, request);

        ConsolePrompt.PrintSuccess("Question updated.");
    }

    private async Task RemoveQuestionAsync(Test test, User teacher)
    {
        ConsolePrompt.PrintCancelHint();
        var question = SelectQuestion(test);
        if (question is null)
            return;

        var confirm = ConsolePrompt.ReadLine($"Remove '{Truncate(question.QuestionText, 50)}'? (y/n)");
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        var request = new RemoveQuestionRequest(test.Id, question.Id);
        await _testService.RemoveQuestionAsync(teacher.Id, request);
        ConsolePrompt.PrintSuccess("Question removed.");
    }

    private async Task EditTestMetadataAsync(Test test, User teacher)
    {
        ConsolePrompt.PrintHeader("EDIT TEST METADATA");
        ConsolePrompt.PrintCancelHint();

        var metadata = ReadTestMetadata();

        var request = new UpdateTestMetadataRequest(test.Id, metadata);
        await _testService.UpdateTestMetadataAsync(teacher.Id, request);
        ConsolePrompt.PrintSuccess("Test details updated.");
    }

    private async Task RescheduleTestAsync(Test test, User teacher)
    {
        ConsolePrompt.PrintHeader("RESCHEDULE TEST");
        ConsolePrompt.PrintCancelHint();

        var newSchedule = ReadTestSchedule();

        var request = new RescheduleTestRequest(test.Id, newSchedule);
        await _testService.RescheduleTestAsync(teacher.Id, request);
        ConsolePrompt.PrintSuccess("Test rescheduled.");
    }

    private async Task ArchiveTestAsync(Test test, User teacher)
    {
        var confirm = ConsolePrompt.ReadLine($"Archive '{test.Title}'? (y/n)");
        if (!confirm.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            ConsolePrompt.PrintInfo("Cancelled.");
            return;
        }

        await _testService.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id);
        ConsolePrompt.PrintSuccess($"Test '{test.Title}' archived.");
    }

    private async Task<Topic?> SelectTopicAsync(bool allowKeepCurrent = false, Guid? currentTopicId = null)
    {
        var topics = await _testService.GetTopicsAsync();
        if (topics.Count == 0)
        {
            ConsolePrompt.PrintError("No topics found. Create a topic first under 'Manage Topics'.");
            return null;
        }

        Console.WriteLine("Topics:");
        PrintTopics(topics);

        var prompt = allowKeepCurrent
            ? "Topic number (0 to keep current)"
            : "Topic number (0 to cancel)";

        var index = ReadIndexInRange(prompt, 0, topics.Count);
        if (index == 0)
        {
            return allowKeepCurrent && currentTopicId.HasValue
                ? topics.FirstOrDefault(t => t.Id == currentTopicId.Value)
                : null;
        }

        return topics[index - 1];
    }

    private static Question? SelectQuestion(Test test)
    {
        var questions = test.Questions.ToList();
        if (questions.Count == 0)
        {
            ConsolePrompt.PrintInfo("This test has no questions yet.");
            return null;
        }

        PrintQuestions(test);
        var index = ReadIndexInRange("Question number (0 to cancel)", 0, questions.Count);
        return index == 0 ? null : questions[index - 1];
    }

    private static TestMetadata ReadTestMetadata()
    {
        var title = ConsolePrompt.ReadValidated("Title", v => InputValidator.ValidateTestTitle(v));
        var description = ReadOptionalValidated(
            "Description (optional, Enter to leave blank)",
            v => InputValidator.ValidateTestDescription(v),
            defaultValue: string.Empty);

        return new TestMetadata(title, description);
    }

    private TestSchedule ReadTestSchedule()
    {
        ConsolePrompt.PrintInfo($"Enter dates in local time ({DateTimeFormat}, e.g. 2026-12-25 14:30).");

        var startUtc = ReadLocalDateTimeAsUtc($"Start time ({DateTimeFormat})");
        DateTime endUtc;
        while (true)
        {
            endUtc = ReadLocalDateTimeAsUtc($"End time ({DateTimeFormat})");
            if (endUtc > startUtc)
                break;

            ConsolePrompt.PrintError("End time must be after start time.");
        }

        var maxMinutes = (int)Math.Floor((endUtc - startUtc).TotalMinutes);
        var durationMinutes = ReadIndexInRange($"Duration in minutes (1-{maxMinutes})", 1, maxMinutes);

        return CreateSchedule(startUtc, endUtc, durationMinutes);
    }

    private TestSchedule CreateSchedule(DateTime startUtc, DateTime endUtc, int durationMinutes)
    {
        var window = new TimeWindow(startUtc, endUtc);
        return new TestSchedule(window, durationMinutes, _clock.UtcNow);
    }

    private static IReadOnlyList<OptionInput> ReadOptions()
    {
        var count = ReadIndexInRange($"Number of options ({MinOptionCount}-{MaxOptionCount})", MinOptionCount, MaxOptionCount);
        var texts = new List<string>(count);

        for (var i = 1; i <= count; i++)
        {
            while (true)
            {
                var text = ConsolePrompt.ReadValidated(
                    $"Option {i}",
                    v => InputValidator.ValidateRequiredText(v, MaxOptionTextLength, "optionText"));

                if (texts.Contains(text, StringComparer.OrdinalIgnoreCase))
                {
                    ConsolePrompt.PrintError("Options must be unique.");
                    continue;
                }

                texts.Add(text);
                break;
            }
        }

        var correctIndex = ReadIndexInRange($"Correct option number (1-{count})", 1, count);
        return texts
            .Select((text, idx) => new OptionInput(text, isCorrect: idx == correctIndex - 1))
            .ToList();
    }

    private static DateTime ReadLocalDateTimeAsUtc(string label)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadRequired(label);
            if (DateTime.TryParseExact(
                    raw,
                    DateTimeFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeLocal,
                    out var localDateTime))
            {
                return localDateTime.ToUniversalTime();
            }

            ConsolePrompt.PrintError($"Invalid date/time format. Use {DateTimeFormat}.");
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

    private static decimal ReadOptionalPositiveDecimal(string label, decimal defaultValue)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadLine(label);
            ConsolePrompt.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value > 0)
                return value;

            ConsolePrompt.PrintError($"Enter a number greater than 0, press Enter to keep current, or type {ConsolePrompt.CancelCommand}.");
        }
    }

    private static string ReadOptionalValidated(string label, Func<string, string> validator, string defaultValue)
    {
        while (true)
        {
            var raw = ConsolePrompt.ReadLine(label);
            ConsolePrompt.ThrowIfCancelled(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return defaultValue;

            try
            {
                return validator(raw);
            }
            catch (ArgumentException ex)
            {
                ConsolePrompt.PrintError(ex.Message);
            }
        }
    }

    private void PrintTestSummaryHeader(Test test)
    {
        var status = test.GetStatus(_clock.UtcNow);
        var archivedTag = test.IsArchived ? " [ARCHIVED]" : string.Empty;
        var startLocal = test.Schedule.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
        var endLocal = test.Schedule.EndTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);

        ConsolePrompt.PrintHeader($"{test.Title}{archivedTag}");
        Console.WriteLine($"Status: {status} | Questions: {test.Questions.Count} | Duration: {test.Schedule.DurationMinutes} min");
        Console.WriteLine($"Window (local): {startLocal} to {endLocal}");
        if (!string.IsNullOrWhiteSpace(test.Description))
            Console.WriteLine($"Description: {test.Description}");
        Console.WriteLine();
    }

    private void PrintTests(IReadOnlyList<Test> tests)
    {
        var now = _clock.UtcNow;
        for (var i = 0; i < tests.Count; i++)
        {
            var t = tests[i];
            var status = t.GetStatus(now);
            var archivedTag = t.IsArchived ? " [ARCHIVED]" : string.Empty;
            var startLocal = t.Schedule.StartTimeUtc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            Console.WriteLine($"{i + 1}. {t.Title}{archivedTag} | {status} | {startLocal} | {t.Schedule.DurationMinutes} min | {t.Questions.Count} Qs");
        }
    }

    private static void PrintTopics(IReadOnlyList<Topic> topics)
    {
        for (var i = 0; i < topics.Count; i++)
            Console.WriteLine($"{i + 1}. {topics[i].Name}");
    }

    private static void PrintQuestions(Test test)
    {
        var questions = test.Questions.ToList();
        if (questions.Count == 0)
        {
            ConsolePrompt.PrintInfo("No questions added yet.");
            return;
        }

        ConsolePrompt.PrintHeader($"QUESTIONS ({questions.Count})");
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var sourceTag = q.IsAiGenerated ? "[AI]" : "[Manual]";
            var topicName = q.Topic?.Name ?? "Unknown Topic";
            Console.WriteLine($"{i + 1}. {sourceTag} ({topicName}, {q.Points} pts) {q.QuestionText}");

            var options = q.Options.ToList();
            for (var j = 0; j < options.Count; j++)
            {
                var marker = options[j].IsCorrect ? "[*]" : "[ ]";
                Console.WriteLine($"   {marker} {options[j].OptionText}");
            }
        }
    }

    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : $"{text[..maxLength]}...";
    }

    private static async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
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
}