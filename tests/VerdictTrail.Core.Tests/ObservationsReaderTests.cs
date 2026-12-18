namespace VerdictTrail.Core.Tests;

public class ObservationsReaderTests
{
    [Fact]
    public void ReadsOneObservationPerLine()
    {
        var observations = ObservationsReader.Read("""
            {"testId":"N.T.A","expected":"201","observed":"409"}

            {"testId":"N.T.B","expected":"any text","observed":""}
            """);

        Assert.Equal(new Observation("N.T.A", "201", "409"), observations["N.T.A"]);
        Assert.Equal(new Observation("N.T.B", "any text", ""), observations["N.T.B"]);
    }

    [Fact]
    public void ReadsEmptyContentAsNoObservations() => Assert.Empty(ObservationsReader.Read(""));

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"testId":"N.T.A","expected":"201"}""")]
    [InlineData("""{"testId":"N.T.A","expected":201,"observed":"409"}""")]
    public void RejectsMalformedLineAndReportsItsNumber(string line)
    {
        var content = """{"testId":"N.T.Z","expected":"a","observed":"a"}""" + "\n" + line;

        var exception = Assert.Throws<InvalidInputException>(() => ObservationsReader.Read(content));

        Assert.Contains("line 2", exception.Message);
    }

    [Fact]
    public void RejectsTwoObservationsForTheSameTest()
    {
        const string Line = """{"testId":"N.T.A","expected":"a","observed":"a"}""";

        Assert.Throws<InvalidInputException>(() => ObservationsReader.Read(Line + "\n" + Line));
    }
}
