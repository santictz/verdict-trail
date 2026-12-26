using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace N;

[TestClass]
public class First
{
    [TestMethod] public void Same() { }
    [TestMethod, DataRow("a b", 1), DataRow(null, 2)] public void Cases(string? text, int number) { }
    [TestMethod(DisplayName = "My name")] public void Named() { }
    [TestMethod, Ignore("no")] public void Skipped() { }
    [TestMethod, DataRow(1)] public void Generic<T>(T value) { }
}

[TestClass]
public class Second
{
    [TestMethod] public void Same() => throw new InvalidOperationException("boom");
    [TestMethod, DataRow(1)] public void Generic<T>(T value) { }
}

public class Outer
{
    [TestClass] public class Inner { [TestMethod] public void Same() { } }
}

public abstract class Base { [TestMethod] public void Inherited() { } }

[TestClass] public class Child : Base;

[TestClass] public class OtherChild : Base;
