namespace Medulla.Core.Models;

public sealed record ProcessCommand(string FileName, IReadOnlyList<string> Arguments);
