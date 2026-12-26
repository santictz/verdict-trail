using System;
using NUnit.Framework;

namespace N;

public class First
{
    [Test] public void Same() { }
    [TestCase("a b", 1), TestCase(null, 2)] public void Cases(string? text, int number) { }
    [TestCase(1, TestName = "My name")] public void Named(int number) { }
    [Test, Ignore("no")] public void Skipped() { }
    [TestCase(1)] public void Generic<T>(T value) { }
}

public class Second
{
    [Test] public void Same() => throw new InvalidOperationException("boom");
    [TestCase(1)] public void Generic<T>(T value) { }
}

public class Outer
{
    public class Inner { [Test] public void Same() { } }
}

public abstract class Base { [Test] public void Inherited() { } }

public class Child : Base;

public class OtherChild : Base;

[TestFixture(1), TestFixture(2)]
public class Instances(int number) { [Test] public void Plain() => Assert.That(number, Is.Positive); }

public class Chosen
{
    [TestCase(1), TestCase(2), TestCase(3, TestName = "Extra"), TestCase(4, TestName = "Cases (extra)"), TestCase(5, TestName = "(edge)")]
    public void Cases(int number) { }
}
