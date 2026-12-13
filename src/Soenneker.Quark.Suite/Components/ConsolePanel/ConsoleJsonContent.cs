using System.Collections.Generic;

namespace Soenneker.Quark;

internal readonly record struct ConsoleJsonContent(string Summary, IReadOnlyList<string> Payloads);
