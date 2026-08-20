using Xunit;

namespace TUtility.Test.CommonTest;

public class CronTests
{
    #region Parse

    [Fact]
    public void Parse_EverySecond_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("* * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Equal(60, cron.Seconds.Count);
    }

    [Fact]
    public void Parse_SpecificSecond_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("5 * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Single(cron.Seconds);
        Assert.Contains(5, cron.Seconds);
    }

    [Fact]
    public void Parse_MultipleSeconds_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("0,15,30,45 * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Equal(4, cron.Seconds.Count);
        Assert.Contains(0, cron.Seconds);
        Assert.Contains(15, cron.Seconds);
        Assert.Contains(30, cron.Seconds);
        Assert.Contains(45, cron.Seconds);
    }

    [Fact]
    public void Parse_RangeSeconds_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("1-5 * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Equal(5, cron.Seconds.Count);
        for (int i = 1; i <= 5; i++)
            Assert.Contains(i, cron.Seconds);
    }

    [Fact]
    public void Parse_StepSeconds_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("*/10 * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Equal(6, cron.Seconds.Count);
        Assert.Contains(0, cron.Seconds);
        Assert.Contains(10, cron.Seconds);
        Assert.Contains(20, cron.Seconds);
        Assert.Contains(30, cron.Seconds);
        Assert.Contains(40, cron.Seconds);
        Assert.Contains(50, cron.Seconds);
    }

    [Fact]
    public void Parse_FullExpression_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("0 0 0 1 * *"));
        Assert.Contains(0, cron.Seconds!);
        Assert.Contains(0, cron.Minutes!);
        Assert.Contains(0, cron.Hours!);
        Assert.Contains(1, cron.DaysOfMonth!);
    }

    [Fact]
    public void Parse_EveryTwoSeconds_ShouldParse()
    {
        var cron = new Cron("*/2");
        Assert.NotNull(cron.Seconds);
        Assert.Equal(30, cron.Seconds.Count);
        Assert.Contains(0, cron.Seconds);
        Assert.Contains(2, cron.Seconds);
        Assert.DoesNotContain(1, cron.Seconds);
    }

    [Fact]
    public void Parse_EmptyString_ShouldReturnFalse()
    {
        var cron = new Cron();
        Assert.False(cron.Parse(""));
    }

    [Fact]
    public void Parse_StepWithRange_ShouldParse()
    {
        var cron = new Cron();
        Assert.True(cron.Parse("5/20 * * * *"));
        Assert.NotNull(cron.Seconds);
        Assert.Contains(5, cron.Seconds);
        Assert.Contains(25, cron.Seconds);
        Assert.Contains(45, cron.Seconds);
        Assert.Equal(3, cron.Seconds.Count);
    }

    [Fact]
    public void Parse_Hours_ShouldParseCorrectly()
    {
        var cron = new Cron("0 0 1-5 * * *");
        Assert.NotNull(cron.Hours);
        Assert.Equal(5, cron.Hours.Count);
        for (int i = 1; i <= 5; i++)
            Assert.Contains(i, cron.Hours);
    }

    [Fact]
    public void Parse_DaysOfMonth_ShouldParseCorrectly()
    {
        var cron = new Cron("0 0 0 1,15 * *");
        Assert.NotNull(cron.DaysOfMonth);
        Assert.Equal(2, cron.DaysOfMonth.Count);
        Assert.Contains(1, cron.DaysOfMonth);
        Assert.Contains(15, cron.DaysOfMonth);
    }

    [Fact]
    public void Parse_Months_ShouldParseCorrectly()
    {
        var cron = new Cron("0 0 0 1 1,6,12 *");
        Assert.NotNull(cron.Months);
        Assert.Equal(3, cron.Months.Count);
        Assert.Contains(1, cron.Months);
        Assert.Contains(6, cron.Months);
        Assert.Contains(12, cron.Months);
    }

    [Fact]
    public void Parse_QuestionMark_ShouldParse()
    {
        var cron = new Cron("0 0 0 ? * *");
        Assert.NotNull(cron.DaysOfMonth);
    }

    #endregion

    #region Week Parsing

    [Fact]
    public void Parse_SpecificDayOfWeek_ShouldParse()
    {
        var cron = new Cron("0 0 0 * * 1");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.True(cron.DaysOfWeek.ContainsKey(1));
    }

    [Fact]
    public void Parse_MultipleDaysOfWeek_ShouldParse()
    {
        var cron = new Cron("0 0 0 * * 1,3,5");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.Equal(3, cron.DaysOfWeek.Count);
        Assert.True(cron.DaysOfWeek.ContainsKey(1));
        Assert.True(cron.DaysOfWeek.ContainsKey(3));
        Assert.True(cron.DaysOfWeek.ContainsKey(5));
    }

    [Fact]
    public void Parse_DayOfWeekRange_ShouldParse()
    {
        var cron = new Cron("0 0 0 * * 1-5");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.Equal(5, cron.DaysOfWeek.Count);
    }

    [Fact]
    public void Parse_DayOfWeekWithHash_ShouldParse()
    {
        var cron = new Cron("0 0 0 ? ? 1#2");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.True(cron.DaysOfWeek.TryGetValue(1, out var index));
        Assert.Equal(2, index);
    }

    [Fact]
    public void Parse_DayOfWeekWithLastHash_ShouldParse()
    {
        var cron = new Cron("0 0 0 ? ? 1#L2");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.True(cron.DaysOfWeek.TryGetValue(1, out var index));
        Assert.Equal(-2, index);
    }

    [Fact]
    public void Parse_AllDaysOfWeek_ShouldParse()
    {
        var cron = new Cron("0 0 0 * * *");
        Assert.NotNull(cron.DaysOfWeek);
        Assert.Equal(7, cron.DaysOfWeek.Count);
    }

    #endregion

    #region IsTime

    [Fact]
    public void IsTime_MatchingTime_ShouldReturnTrue()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        Assert.True(cron.IsTime(time));
    }

    [Fact]
    public void IsTime_NonMatchingSecond_ShouldReturnFalse()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 1);
        Assert.False(cron.IsTime(time));
    }

    [Fact]
    public void IsTime_NonMatchingMinute_ShouldReturnFalse()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 12, 1, 0);
        Assert.False(cron.IsTime(time));
    }

    [Fact]
    public void IsTime_EverySecond_ShouldAlwaysMatch()
    {
        var cron = new Cron("* * * * * *");
        Assert.True(cron.IsTime(DateTime.UtcNow));
        Assert.True(cron.IsTime(new DateTime(2024, 1, 1, 0, 0, 0)));
        Assert.True(cron.IsTime(new DateTime(2024, 12, 31, 23, 59, 59)));
    }

    [Fact]
    public void IsTime_SpecificDay_ShouldMatchOnlyThatDay()
    {
        var cron = new Cron("0 0 0 15 * *");
        Assert.True(cron.IsTime(new DateTime(2024, 6, 15, 0, 0, 0)));
        Assert.False(cron.IsTime(new DateTime(2024, 6, 14, 0, 0, 0)));
    }

    [Fact]
    public void IsTime_SpecificMonth_ShouldMatchOnlyThatMonth()
    {
        var cron = new Cron("0 0 0 1 6 *");
        Assert.True(cron.IsTime(new DateTime(2024, 6, 1, 0, 0, 0)));
        Assert.False(cron.IsTime(new DateTime(2024, 7, 1, 0, 0, 0)));
    }

    [Fact]
    public void IsTime_NotParsed_ShouldReturnFalse()
    {
        var cron = new Cron();
        Assert.False(cron.IsTime(DateTime.UtcNow));
    }

    [Fact]
    public void IsTime_SpecificHour_ShouldMatch()
    {
        var cron = new Cron("0 0 12 * * *");
        Assert.True(cron.IsTime(new DateTime(2024, 6, 15, 12, 0, 0)));
        Assert.False(cron.IsTime(new DateTime(2024, 6, 15, 13, 0, 0)));
    }

    [Fact]
    public void IsTime_DayOfWeek_ShouldMatch()
    {
        var cron = new Cron("0 0 0 * * 1");
        var monday = new DateTime(2024, 1, 1, 0, 0, 0);
        Assert.True(cron.IsTime(monday));
        var tuesday = new DateTime(2024, 1, 2, 0, 0, 0);
        Assert.False(cron.IsTime(tuesday));
    }

    #endregion

    #region GetNext

    [Fact]
    public void GetNext_EverySecond_ShouldReturnNextSecond()
    {
        var cron = new Cron("* * * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 1), next);
    }

    /// <summary>验证每分钟第 1 秒表达式能够连续计算后续触发点。</summary>
    [Fact]
    public void GetNext_EveryMinuteAtSecondOne_ShouldKeepRecurring()
    {
        var cron = new Cron("1 */1 * * * ?");
        var first = cron.GetNext(new DateTime(2026, 8, 20, 10, 30, 0));
        var second = cron.GetNext(first);

        Assert.Equal(new DateTime(2026, 8, 20, 10, 30, 1), first);
        Assert.Equal(new DateTime(2026, 8, 20, 10, 31, 1), second);
    }

    [Fact]
    public void GetNext_SpecificSecond_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("30 * * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 30), next);
    }

    [Fact]
    public void GetNext_SpecificMinute_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 30 * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 30, 0), next);
    }

    [Fact]
    public void GetNext_SpecificHour_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 10, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 0), next);
    }

    [Fact]
    public void GetNext_AfterSpecificHour_ShouldReturnNextDay()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 14, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 16, 12, 0, 0), next);
    }

    [Fact]
    public void GetNext_SpecificDayOfMonth_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 0 0 15 * *");
        var time = new DateTime(2024, 6, 10, 0, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 0, 0, 0), next);
    }

    [Fact]
    public void GetNext_WithMilliseconds_ShouldAlign()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0, 500);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 16, 12, 0, 0), next);
    }

    [Fact]
    public void GetNext_StaticMethod_ShouldReturnEarliest()
    {
        var crons = new[] { "0 0 10 * * *", "0 0 12 * * *", "0 0 14 * * *" };
        var time = new DateTime(2024, 6, 15, 8, 0, 0);
        var next = Cron.GetNext(crons, time);
        Assert.Equal(new DateTime(2024, 6, 15, 10, 0, 0), next);
    }

    #endregion

    #region GetPrevious



    [Fact]
    public void GetPrevious_SpecificSecond_ShouldReturnPreviousOccurrence()
    {
        var cron = new Cron("30 * * * * *");
        var time = new DateTime(2024, 6, 15, 12, 1, 0);
        var prev = cron.GetPrevious(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 30), prev);
    }

    [Fact]
    public void GetPrevious_SpecificHour_ShouldReturnPreviousOccurrence()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 14, 0, 0);
        var prev = cron.GetPrevious(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 0), prev);
    }

    [Fact]
    public void GetPrevious_BeforeSpecificHour_ShouldReturnPreviousDay()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 10, 0, 0);
        var prev = cron.GetPrevious(time);
        Assert.Equal(new DateTime(2024, 6, 14, 12, 0, 0), prev);
    }

    [Fact]
    public void GetPrevious_StaticMethod_ShouldReturnLatest()
    {
        var crons = new[] { "0 0 10 * * *", "0 0 12 * * *", "0 0 14 * * *" };
        var time = new DateTime(2024, 6, 15, 16, 0, 0);
        var prev = Cron.GetPrevious(crons, time);
        Assert.Equal(new DateTime(2024, 6, 15, 14, 0, 0), prev);
    }

    #endregion

    #region ToString

    [Fact]
    public void ToString_ShouldReturnExpression()
    {
        var expression = "0 0 12 * * *";
        var cron = new Cron(expression);
        Assert.Equal(expression, cron.ToString());
    }

    [Fact]
    public void ToString_NotParsed_ShouldReturnCron()
    {
        var cron = new Cron();
        Assert.Equal("Cron", cron.ToString());
    }

    #endregion

    #region Constructor

    [Fact]
    public void Constructor_WithExpression_ShouldParse()
    {
        var cron = new Cron("*/5 * * * *");
        Assert.NotNull(cron.Seconds);
        Assert.Equal(12, cron.Seconds.Count);
    }

    [Fact]
    public void Constructor_Default_ShouldHaveNullCollections()
    {
        var cron = new Cron();
        Assert.Null(cron.Seconds);
        Assert.Null(cron.DaysOfWeek);
    }

    #endregion

    #region Sunday Property

    [Fact]
    public void Sunday_DefaultValue_ShouldBeZero()
    {
        var cron = new Cron();
        Assert.Equal(0, cron.Sunday);
    }

    [Fact]
    public void Sunday_SetToCustomValue_ShouldWork()
    {
        var cron = new Cron { Sunday = 1 };
        Assert.Equal(1, cron.Sunday);
    }

    #endregion

    #region Complex Expressions

    [Fact]
    public void ComplexExpression_Workday_ShouldParse()
    {
        var cron = new Cron("0 0 2 * * 1-5");
        Assert.NotNull(cron.Seconds);
        Assert.NotNull(cron.Hours);
        Assert.NotNull(cron.DaysOfWeek);
        Assert.Contains(2, cron.Hours);
    }

    [Fact]
    public void ComplexExpression_FirstDayOfMonth_ShouldParse()
    {
        var cron = new Cron("0 0 0 1 * *");
        Assert.Contains(1, cron.DaysOfMonth!);
    }

    [Fact]
    public void ComplexExpression_EveryMinute_ShouldParse()
    {
        var cron = new Cron("0 * * * * *");
        Assert.Contains(0, cron.Seconds!);
        Assert.Equal(60, cron.Minutes!.Count);
    }

    [Fact]
    public void ComplexExpression_MixedRangeAndStep_ShouldParse()
    {
        var cron = new Cron("0 1-10,13,25/3 * * *");
        Assert.NotNull(cron.Minutes);
        Assert.Contains(1, cron.Minutes);
        Assert.Contains(10, cron.Minutes);
        Assert.Contains(13, cron.Minutes);
        Assert.Contains(25, cron.Minutes);
    }

    #endregion
}
