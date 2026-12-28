using Quizzer.ConsoleUI.Helpers;
using Quizzer.Core.Common;
using Quizzer.Core.Entities;
using Quizzer.Core.Interfaces;
using Quizzer.Core.ValueObjects;

namespace Quizzer.ConsoleUI.Menus;

public sealed class TeacherTestMenu
{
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
            ConsoleOutput.PrintHeader($"MANAGE TESTS & QUESTIONS - {teacher.Name}");
            Console.WriteLine("1. Manage Topics");
            Console.WriteLine("2. Create Test");
            Console.WriteLine("3. View My Tests");
            Console.WriteLine("4. Manage a Test (Questions / Edit / Reschedule / Archive)");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    await MenuRunner.RunSafeAsync(() => ManageTopicsAsync(teacher));
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => CreateTestAsync(teacher));
                    break;
                case "3":
                    await MenuRunner.RunSafeAsync(() => ListTestsAsync(teacher));
                    break;
                case "4":
                    await ManageSelectedTestAsync(teacher);
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    // Topic management & test overview
    private async Task ManageTopicsAsync(User teacher)
    {
        ConsoleOutput.PrintHeader("TOPICS");
        var topics = await _testService.GetTopicsAsync();

        if (topics.Count == 0)
            ConsoleOutput.PrintInfo("No topics created yet.");
        else
            PrintTopics(topics);

        Console.WriteLine();
        ConsoleOutput.PrintCancelHint();
        var validName = ConsolePrompt.ReadValidated(
            "New topic name",
            candidateName => InputValidator.ValidateTopicName(candidateName));

        var createdTopic = await _testService.CreateTopicAsync(teacher.Id, validName);
        ConsoleOutput.PrintSuccess($"Topic '{createdTopic.Name}' created.");
    }

    private async Task CreateTestAsync(User teacher)
    {
        ConsoleOutput.PrintFormHeader("CREATE TEST");

        var metadata = ReadTestMetadata();
        var schedule = ReadTestSchedule();

        var request = new CreateTestRequest(metadata, schedule);
        var test = await _testService.CreateTestAsync(teacher.Id, request);

        ConsoleOutput.PrintSuccess($"Test '{test.Title}' created (ID: {test.Id}).");
    }

    private async Task ListTestsAsync(User teacher)
    {
        ConsoleOutput.PrintHeader("MY TESTS");
        var tests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        if (tests.Count == 0)
        {
            ConsoleOutput.PrintInfo("You have not created any tests yet.");
            return;
        }

        var now = _clock.UtcNow;
        for (var i = 0; i < tests.Count; i++)
            PrintTestRow(tests[i], i + 1, now);
    }

    // Selected test management
    private async Task ManageSelectedTestAsync(User teacher)
    {
        var selectedTest = await MenuRunner.TryRunAsync(() => SelectTestAsync(teacher));
        if (selectedTest is null)
            return;

        while (true)
        {
            var test = await MenuRunner.TryRunAsync<Test>(async () =>
                await _testService.GetTestDetailsAsync(actorId: teacher.Id, testId: selectedTest.Id));
            if (test is null)
                return;

            PrintTestSummaryHeader(test);
            Console.WriteLine("1. View Questions & Options");
            Console.WriteLine("2. Add Manual Question");
            Console.WriteLine("3. Update Question Details");
            Console.WriteLine("4. Remove Question");
            Console.WriteLine("5. Edit Test Title / Description");
            Console.WriteLine("6. Reschedule Test");
            Console.WriteLine("7. Archive Test");
            Console.WriteLine("0. Back");

            var choice = ConsoleInput.ReadLine("Select an option");
            switch (choice)
            {
                case "1":
                    PrintQuestions(test);
                    ConsoleOutput.Pause();
                    break;
                case "2":
                    await MenuRunner.RunSafeAsync(() => AddQuestionAsync(test, teacher));
                    break;
                case "3":
                    await MenuRunner.RunSafeAsync(() => UpdateQuestionAsync(test, teacher));
                    break;
                case "4":
                    await MenuRunner.RunSafeAsync(() => RemoveQuestionAsync(test, teacher));
                    break;
                case "5":
                    await MenuRunner.RunSafeAsync(() => EditTestMetadataAsync(test, teacher));
                    break;
                case "6":
                    await MenuRunner.RunSafeAsync(() => RescheduleTestAsync(test, teacher));
                    break;
                case "7":
                    await MenuRunner.RunSafeAsync(() => ArchiveTestAsync(test, teacher));
                    break;
                case "0":
                    return;
                default:
                    ConsoleOutput.PrintError("Invalid option.");
                    break;
            }
        }
    }

    private async Task<Test?> SelectTestAsync(User teacher)
    {
        var tests = await _testService.GetAllTestsByTeacherAsync(teacher.Id);
        if (tests.Count == 0)
        {
            ConsoleOutput.PrintInfo("No tests available. Create a test first.");
            ConsoleOutput.Pause();
            return null;
        }

        var now = _clock.UtcNow;
        ConsoleOutput.PrintFormHeader("SELECT A TEST");
        return ConsolePrompt.SelectOrCancel(
            tests,
            "Test",
            (test, rowNumber) => PrintTestRow(test, rowNumber, now));
    }

    private void PrintTestSummaryHeader(Test test)
    {
        var status = test.GetStatus(_clock.UtcNow);
        var archivedTag = test.IsArchived ? " [ARCHIVED]" : string.Empty;
        var startTimeLocal = ConsoleFormat.FormatLocalDateTime(test.Schedule.StartTimeUtc);
        var endTimeLocal = ConsoleFormat.FormatLocalDateTime(test.Schedule.EndTimeUtc);

        ConsoleOutput.PrintHeader($"{test.Title}{archivedTag}");
        Console.WriteLine($"Status: {status} | Questions: {test.Questions.Count} | Duration: {test.Schedule.DurationMinutes} min");
        Console.WriteLine($"Window (local): {startTimeLocal} to {endTimeLocal}");
        if (!string.IsNullOrWhiteSpace(test.Description))
            Console.WriteLine($"Description: {test.Description}");
        Console.WriteLine();
    }

    private static void PrintQuestions(Test test)
    {
        var questions = test.Questions.ToList();
        if (questions.Count == 0)
        {
            ConsoleOutput.PrintInfo("No questions added yet.");
            return;
        }

        ConsoleOutput.PrintHeader($"QUESTIONS ({questions.Count})");
        for (var i = 0; i < questions.Count; i++)
        {
            var question = questions[i];
            var sourceTag = question.IsAiGenerated ? "[AI]" : "[Manual]";
            var topicName = question.Topic?.Name ?? "Unknown Topic";
            Console.WriteLine($"{i + 1}. {sourceTag} ({topicName}, {question.Points} pts) {question.QuestionText}");

            foreach (var option in question.Options)
            {
                var correctMarker = option.IsCorrect ? "[*]" : "[ ]";
                Console.WriteLine($"   {correctMarker} {option.OptionText}");
            }
        }
    }

    private async Task AddQuestionAsync(Test test, User teacher)
    {
        ConsoleOutput.PrintFormHeader($"ADD QUESTION - {test.Title}");

        var topic = await SelectRequiredTopicAsync();
        if (topic is null)
            return;

        var questionText = ConsolePrompt.ReadValidated(
            "Question text",
            candidateText => InputValidator.ValidateRequiredText(candidateText, QuestionDetails.MaxTextLength, "questionText"));

        var points = ConsolePrompt.ReadPositiveDecimal("Points (e.g. 1 or 2.5)");
        var options = ReadOptions();

        var details = new QuestionDetails(topic.Id, questionText, points);
        var request = new AddManualQuestionRequest(test.Id, details, options);
        var question = await _testService.AddManualQuestionAsync(teacher.Id, request);

        ConsoleOutput.PrintSuccess($"Question added ({question.Points} pts, {question.Options.Count} options).");
    }

    private static IReadOnlyList<OptionInput> ReadOptions()
    {
        var count = ConsolePrompt.ReadIndexInRange(
            $"Number of options ({OptionRules.MinCount}-{OptionRules.MaxCount})",
            OptionRules.MinCount,
            OptionRules.MaxCount);
        var optionTexts = new List<string>(count);

        for (var i = 1; i <= count; i++)
            optionTexts.Add(ReadUniqueOptionText(i, optionTexts));

        var correctIndex = ConsolePrompt.ReadIndexInRange($"Correct option number (1-{count})", 1, count);
        return optionTexts
            .Select((text, optionIndex) => new OptionInput(text, isCorrect: optionIndex == correctIndex - 1))
            .ToList();
    }

    private static string ReadUniqueOptionText(int optionNumber, IEnumerable<string> existing)
    {
        while (true)
        {
            var optionText = ConsolePrompt.ReadValidated(
                $"Option {optionNumber}",
                candidateText => InputValidator.ValidateRequiredText(candidateText, OptionRules.MaxTextLength, "optionText"));

            if (!existing.Contains(optionText, StringComparer.OrdinalIgnoreCase))
                return optionText;

            ConsoleOutput.PrintError("Options must be unique.");
        }
    }

    private async Task UpdateQuestionAsync(Test test, User teacher)
    {
        ConsoleOutput.PrintCancelHint();
        var question = SelectQuestion(test);
        if (question is null)
            return;

        ConsoleOutput.PrintHeader("UPDATE QUESTION DETAILS");
        ConsoleOutput.PrintInfo("Press Enter to keep the current value.");

        var topic = await SelectTopicOrKeepCurrentAsync(question.TopicId);
        if (topic is null)
            return;

        var newText = ConsolePrompt.ReadOptionalValidated(
            $"Question text [{ConsoleFormat.Truncate(question.QuestionText, 40)}]",
            candidateText => InputValidator.ValidateRequiredText(candidateText, QuestionDetails.MaxTextLength, "questionText"),
            question.QuestionText);

        var newPoints = ConsolePrompt.ReadOptionalPositiveDecimal($"Points [{question.Points}]", question.Points);

        var details = new QuestionDetails(topic.Id, newText, newPoints);
        var request = new UpdateQuestionRequest(test.Id, question.Id, details);
        await _testService.UpdateQuestionDetailsAsync(teacher.Id, request);

        ConsoleOutput.PrintSuccess("Question updated.");
    }

    private async Task RemoveQuestionAsync(Test test, User teacher)
    {
        ConsoleOutput.PrintCancelHint();
        var question = SelectQuestion(test);
        if (question is null)
            return;

        if (!ConsolePrompt.ConfirmAction($"Remove '{ConsoleFormat.Truncate(question.QuestionText, 50)}'?"))
            return;

        var request = new RemoveQuestionRequest(test.Id, question.Id);
        await _testService.RemoveQuestionAsync(teacher.Id, request);
        ConsoleOutput.PrintSuccess("Question removed.");
    }

    private async Task EditTestMetadataAsync(Test test, User teacher)
    {
        ConsoleOutput.PrintFormHeader("EDIT TEST METADATA");

        var metadata = ReadTestMetadata();
        var request = new UpdateTestMetadataRequest(test.Id, metadata);
        await _testService.UpdateTestMetadataAsync(teacher.Id, request);
        ConsoleOutput.PrintSuccess("Test details updated.");
    }

    private async Task RescheduleTestAsync(Test test, User teacher)
    {
        ConsoleOutput.PrintFormHeader("RESCHEDULE TEST");

        var newSchedule = ReadTestSchedule();
        var request = new RescheduleTestRequest(test.Id, newSchedule);
        await _testService.RescheduleTestAsync(teacher.Id, request);
        ConsoleOutput.PrintSuccess("Test rescheduled.");
    }

    private async Task ArchiveTestAsync(Test test, User teacher)
    {
        if (!ConsolePrompt.ConfirmAction($"Archive '{test.Title}'?"))
            return;

        await _testService.ArchiveTestAsync(actorId: teacher.Id, testId: test.Id);
        ConsoleOutput.PrintSuccess($"Test '{test.Title}' archived.");
    }

    // Shared selection & input helpers
    private async Task<Topic?> SelectRequiredTopicAsync()
    {
        var topics = await LoadAndPrintTopicsAsync();
        if (topics is null)
            return null;

        var selectedNumber = ConsolePrompt.ReadIndexInRange("Topic number (0 to cancel)", 0, topics.Count);
        return selectedNumber == 0 ? null : topics[selectedNumber - 1];
    }

    private async Task<Topic?> SelectTopicOrKeepCurrentAsync(Guid currentTopicId)
    {
        var topics = await LoadAndPrintTopicsAsync();
        if (topics is null)
            return null;

        var selectedNumber = ConsolePrompt.ReadIndexInRange("Topic number (0 to keep current)", 0, topics.Count);
        return selectedNumber == 0
            ? topics.FirstOrDefault(topic => topic.Id == currentTopicId)
            : topics[selectedNumber - 1];
    }

    private async Task<IReadOnlyList<Topic>?> LoadAndPrintTopicsAsync()
    {
        var topics = await _testService.GetTopicsAsync();
        if (topics.Count == 0)
        {
            ConsoleOutput.PrintError("No topics found. Create a topic first under 'Manage Topics'.");
            return null;
        }

        Console.WriteLine("Topics:");
        PrintTopics(topics);
        return topics;
    }

    private static Question? SelectQuestion(Test test)
    {
        var questions = test.Questions.ToList();
        if (questions.Count == 0)
        {
            ConsoleOutput.PrintInfo("This test has no questions yet.");
            return null;
        }

        PrintQuestions(test);
        var selectedNumber = ConsolePrompt.ReadIndexInRange("Question number (0 to cancel)", 0, questions.Count);
        return selectedNumber == 0 ? null : questions[selectedNumber - 1];
    }

    private static TestMetadata ReadTestMetadata()
    {
        var title = ConsolePrompt.ReadValidated(
            "Title",
            candidateTitle => InputValidator.ValidateTestTitle(candidateTitle));
        var description = ConsolePrompt.ReadOptionalValidated(
            "Description (optional, Enter to leave blank)",
            candidateDescription => InputValidator.ValidateTestDescription(candidateDescription),
            defaultValue: string.Empty);

        return new TestMetadata(title, description);
    }

    private TestSchedule ReadTestSchedule()
    {
        ConsoleOutput.PrintInfo($"Enter dates in local time ({ConsoleFormat.DateTimeFormat}, e.g. 2026-12-25 14:30).");

        var startUtc = ReadFutureLocalDateTimeAsUtc($"Start time ({ConsoleFormat.DateTimeFormat})");
        var endUtc = ReadEndTimeAfterStart(startUtc);

        var maxMinutes = (int)Math.Floor((endUtc - startUtc).TotalMinutes);
        var durationMinutes = ConsolePrompt.ReadIndexInRange($"Duration in minutes (1-{maxMinutes})", 1, maxMinutes);

        return new TestSchedule(new TimeWindow(startUtc, endUtc), durationMinutes, _clock.UtcNow);
    }

    private DateTime ReadFutureLocalDateTimeAsUtc(string label)
    {
        while (true)
        {
            var startUtc = ConsolePrompt.ReadLocalDateTimeAsUtc(label);
            if (startUtc > _clock.UtcNow)
                return startUtc;

            ConsoleOutput.PrintError("Start time must be in the future.");
        }
    }

    private static DateTime ReadEndTimeAfterStart(DateTime startUtc)
    {
        while (true)
        {
            var endUtc = ConsolePrompt.ReadLocalDateTimeAsUtc($"End time ({ConsoleFormat.DateTimeFormat})");
            if (endUtc > startUtc)
                return endUtc;

            ConsoleOutput.PrintError("End time must be after start time.");
        }
    }

    private static void PrintTestRow(Test test, int number, DateTime now)
    {
        var status = test.GetStatus(now);
        var archivedTag = test.IsArchived ? " [ARCHIVED]" : string.Empty;
        var startTimeLocal = ConsoleFormat.FormatLocalDateTime(test.Schedule.StartTimeUtc);
        Console.WriteLine($"{number}. {test.Title}{archivedTag} | {status} | {startTimeLocal} | {test.Schedule.DurationMinutes} min | {test.Questions.Count} Qs");
    }

    private static void PrintTopics(IReadOnlyList<Topic> topics)
    {
        for (var i = 0; i < topics.Count; i++)
            Console.WriteLine($"{i + 1}. {topics[i].Name}");
    }
}