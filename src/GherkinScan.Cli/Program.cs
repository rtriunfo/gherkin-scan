using GherkinScan.Cli;

using var stdout = Cli.CreateStandardWriter(Console.OpenStandardOutput());
using var stderr = Cli.CreateStandardWriter(Console.OpenStandardError());
return Cli.Run(args, stdout, stderr);
