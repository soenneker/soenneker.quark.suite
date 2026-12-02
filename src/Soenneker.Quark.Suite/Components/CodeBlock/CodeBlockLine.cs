namespace Soenneker.Quark;

/// <summary>A one-based line number and the unformatted source text passed to a code block line template.</summary>
public readonly record struct CodeBlockLine(int Number, string Text);
