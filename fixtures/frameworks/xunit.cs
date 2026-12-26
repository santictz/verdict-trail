using System;
using Xunit;

namespace N;

public class First
{
    [Fact] public void Same() { }
    [Theory, InlineData("a b", 1), InlineData(null, 2)] public void Cases(string? text, int number) => Assert.True(number > 0, text);
    [Fact(DisplayName = "My name")] public void Named() { }
    [Fact(Skip = "no")] public void Skipped() { }
    [Theory, InlineData(1)] public void Generic<T>(T value) => Assert.NotNull(value);
}

public class Second
{
    [Fact] public void Same() => throw new InvalidOperationException("boom");
    [Theory, InlineData(1)] public void Generic<T>(T value) => Assert.NotNull(value);
}

public class Outer
{
    public class Inner { [Fact] public void Same() { } }
}

public abstract class Base { [Fact] public void Inherited() { } }

public class Child : Base;

public class OtherChild : Base;
