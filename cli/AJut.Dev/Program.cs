namespace AJut.Dev
{
    using System;
    using System.Threading.Tasks;

    public static class Program
    {
        public static async Task<int> Main (string[] arguments)
        {
            using NuGetIndex nuget = new NuGetIndex();
            return (int)await new CommandLine(Terminal.ForConsole(), Environment.CurrentDirectory, nuget).RunAsync(arguments);
        }
    }
}
