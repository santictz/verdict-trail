using System;
using TUnit.Core;

namespace N;

public class First
{
    [Test] public void Same() { }
    [Test, Arguments("a b", 1), Arguments(null, 2)] public void Cases(string? text, int number) { }
    [Test, DisplayName("My name")] public void Named() { }
    [Test, Skip("no")] public void Skipped() { }
    [Test, Arguments(1)] public void Generic<T>(T value) { }
}

public class Second
{
    [Test] public void Same() => throw new InvalidOperationException("boom");
    [Test, Arguments(1)] public void Generic<T>(T value) { }
}

public class Outer
{
    public class Inner { [Test] public void Same() { } }
}

public abstract class Base { [Test] public void Inherited() { } }

[InheritsTests] public class Child : Base;

[InheritsTests] public class OtherChild : Base;

[Arguments(1), Arguments(2)]
public class Instances(int number) { [Test] public void Plain() => _ = number; }
