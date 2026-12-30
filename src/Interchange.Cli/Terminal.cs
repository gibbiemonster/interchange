// Copyright 2026 gibbiemonster
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text;

namespace Interchange.Cli;

/// <summary>Results go to <see cref="Out"/>; prompts and messages go to <see cref="Error"/>, so a script can pipe the results.</summary>
internal class Terminal
{
    public virtual TextWriter Out => Console.Out;
    public virtual TextWriter Error => Console.Error;
    public virtual bool Interactive => !Console.IsInputRedirected;

    public virtual string? ReadLine() => Console.ReadLine();

    public virtual Stream OpenInput() => Console.OpenStandardInput();

    /// <summary>Reads a line without showing it.</summary>
    public virtual string ReadHidden()
    {
        var typed = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key != ConsoleKey.Backspace) typed.Append(key.KeyChar);
            else if (typed.Length > 0) typed.Length--;
        }
        Error.WriteLine();
        return typed.ToString();
    }
}
