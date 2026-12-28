using Quizzer.Core.Common;

namespace Quizzer.Tests.Common;

public sealed class InputValidatorTests
{
    [Theory]
    [InlineData("alice@quizzer.com", "alice@quizzer.com")]
    [InlineData("  ALICE@Quizzer.COM ", "alice@quizzer.com")]
    [InlineData("admin@quizzer.local", "admin@quizzer.local")]
    [InlineData("user.name+tag@sub.domain.in", "user.name+tag@sub.domain.in")]
    public void ValidateAndNormalizeEmail_ValidInput_ReturnsNormalized(string input, string expected)
    {
        var result = InputValidator.ValidateAndNormalizeEmail(input);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("missing-at.com")]
    [InlineData("user@.com")]
    [InlineData("user..name@quizzer.com")]
    [InlineData("user@-bad.com")]
    [InlineData("user@domain.a")]
    public void ValidateAndNormalizeEmail_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateAndNormalizeEmail(input));
    }

    [Theory]
    [InlineData("Alice")]
    [InlineData("Vishal Menariya")]
    [InlineData("O'Brien")]
    [InlineData("Jean-Luc")]
    [InlineData("A. P. J. Kalam")]
    public void ValidateName_ValidInput_ReturnsTrimmedName(string input)
    {
        var result = InputValidator.ValidateName($"  {input}  ");

        Assert.Equal(input, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Alice123")]
    [InlineData("Alice@")]
    public void ValidateName_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateName(input));
    }

    [Theory]
    [InlineData("Admin@123")]
    [InlineData("Pass@123")]
    [InlineData("Strong!Pass9")]
    public void ValidatePassword_ValidInput_ReturnsPassword(string input)
    {
        var result = InputValidator.ValidatePassword(input);

        Assert.Equal(input, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("        ")]
    [InlineData("Short@1")]
    [InlineData("alllowercase@1")]
    [InlineData("ALLUPPERCASE@1")]
    [InlineData("NoSpecial123")]
    [InlineData("NoDigits@abc")]
    [InlineData("Has Space@123")]
    public void ValidatePassword_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => InputValidator.ValidatePassword(input));
    }

    [Theory]
    [InlineData("C#")]
    [InlineData("ASP.NET Core")]
    [InlineData("CI/CD")]
    public void ValidateTopicName_ValidInput_ReturnsTrimmed(string input)
    {
        Assert.Equal(input, InputValidator.ValidateTopicName(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("#InvalidStart")]
    public void ValidateTopicName_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateTopicName(input));
    }

    [Theory]
    [InlineData("C# Fundamentals")]
    [InlineData("ASP.NET Core (v10): Intro")]
    public void ValidateTestTitle_ValidInput_ReturnsTrimmed(string input)
    {
        Assert.Equal(input, InputValidator.ValidateTestTitle($"  {input}  "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("AB")]
    [InlineData("#StartsWithSymbol")]
    public void ValidateTestTitle_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateTestTitle(input));
    }

    [Fact]
    public void ValidateTestDescription_NullOrTooLong_HandlesCorrectly()
    {
        Assert.Equal(string.Empty, InputValidator.ValidateTestDescription(null));
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateTestDescription(new string('a', 501)));
    }

    [Fact]
    public void ValidateOptionalText_NullOrTooLong_HandlesCorrectly()
    {
        Assert.Equal(string.Empty, InputValidator.ValidateOptionalText(null, maxLength: 5, "Note", "note"));
        Assert.Equal("hello", InputValidator.ValidateOptionalText("  hello  ", maxLength: 5, "Note", "note"));
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateOptionalText("123456", maxLength: 5, "Note", "note"));
    }

    [Fact]
    public void ValidateRequiredText_EnforcesMaxLength()
    {
        Assert.Equal("hello", InputValidator.ValidateRequiredText("  hello  ", maxLength: 10, "field"));
        Assert.Throws<ArgumentException>(() => InputValidator.ValidateRequiredText("123456", maxLength: 5, "field"));
    }
}