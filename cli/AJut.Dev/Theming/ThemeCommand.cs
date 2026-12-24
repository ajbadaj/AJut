namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// Writes the AJut theme, which is kept in WinUI3's XAML, into every file that repeats it, or checks that they all follow it
    /// </summary>
    public sealed class ThemeCommand : DevCommand
    {
        private const string kWrite = "write";
        private const string kCheck = "check";
        private const string kRepo = "--repo";

        private readonly string m_folder;

        public ThemeCommand (Terminal terminal, string folder) : base(terminal)
        {
            m_folder = folder;
        }

        public override string Name => "theme";

        public override string Summary => "Write the AJut theme into every file that repeats it, or check that they follow it";

        public override string Help => $"""
            ajut.dev theme {kWrite} [{kRepo} <folder>]
            ajut.dev theme {kCheck} [{kRepo} <folder>]

            The AJut theme is kept in WinUI3's XAML, in {WinUI3ThemeReader.kFolder}. Change a color or a key there, and run:

              {kWrite}    Puts it in the files that repeat the theme:
                         {AJutUXThemeWriter.kFolder}    AJutPalette's four tables, and AJutThemeKeys
                         {WpfThemeWriter.kFolder}    the two palettes and the two touch overlays
                         {AndroidThemeWriter.kFolder}    the colors of Theme.AJut, light and dark
              {kCheck}    Changes nothing, and fails if {kWrite} would

              {kRepo} <folder>    A clone of the AJut repository. Left out, it's the one you run this in.

            Only what a file says for the theme's keys is written. Its comments and its order stay, and a new key goes in after
            the one it follows in the XAML. When a key goes away, a comment that was above it stays, and this says so.

            Exit codes: 0 every file follows the theme. 1 something failed, or {kCheck} found a file that doesn't follow it.
            2 the command line is wrong.
            """;

        public override Task<eExitCode> RunAsync (IReadOnlyList<string> arguments)
        {
            CommandArguments parsed = CommandArguments.Parse(arguments, flags: [], options: [kRepo], maxValues: 1);
            string action = parsed.ValueOrNull(0);
            if (action is not (kWrite or kCheck))
            {
                throw new AJutDevException(eExitCode.BadUsage, $"Say which: ajut.dev {this.Name} {kWrite}, or ajut.dev {this.Name} {kCheck}.");
            }

            AJutCheckout checkout = AJutCheckout.FindFor(parsed.OptionOrNull(kRepo), m_folder, this.Terminal);
            IReadOnlyList<ThemeTextFile> files = ThemeWriter.Write(checkout.Folder);
            return Task.FromResult(action == kWrite ? this.Save(files) : this.Check(files));
        }

        public override IReadOnlyList<string> AskForParameters ()
        {
            string answer = this.Terminal.Ask($"{kWrite} or {kCheck}? (Enter for {kCheck}, which changes nothing)");
            return [answer.Length == 0 ? kCheck : answer];
        }

        private eExitCode Save (IReadOnlyList<ThemeTextFile> files)
        {
            List<ThemeTextFile> outOfStep = files.Where(file => !file.IsInStep).ToList();
            for (int index = 0; index < outOfStep.Count; ++index)
            {
                try
                {
                    outOfStep[index].Save();
                }
                catch (AJutDevException exc)
                {
                    throw new AJutDevException(exc.ExitCode, $"{exc.Message} {CountOf(index, "file")} {(index == 1 ? "was" : "were")} written before it. Running this again writes the rest.", exc);
                }

                this.SayWhatDiffers(outOfStep[index]);
            }

            this.Terminal.Say($"Wrote {CountOf(outOfStep.Count, "file")}. {CountOf(files.Count - outOfStep.Count, "file")} already followed the theme.");
            return eExitCode.Success;
        }

        private eExitCode Check (IReadOnlyList<ThemeTextFile> files)
        {
            List<ThemeTextFile> outOfStep = files.Where(file => !file.IsInStep).ToList();
            outOfStep.ForEach(this.SayWhatDiffers);
            if (outOfStep.Count > 0)
            {
                this.Terminal.SayError($"{outOfStep.Count} of {CountOf(files.Count, "file")} don't follow the theme. ajut.dev {this.Name} {kWrite} brings them up to date.");
                return eExitCode.Failed;
            }

            this.Terminal.Say($"All {CountOf(files.Count, "file")} follow the theme.");
            return eExitCode.Success;
        }

        private void SayWhatDiffers (ThemeTextFile file)
        {
            this.Terminal.Say(file.Name);
            this.SayKeys("new", file.Added);
            this.SayKeys("changed", file.Changed);
            this.SayKeys("gone", file.Removed.Select(key => file.LeftAComment.Contains(key) ? $"{key} (the comment above it is still there)" : key));
        }

        private void SayKeys (string what, IEnumerable<string> keys)
        {
            foreach (string key in keys.Distinct())
            {
                this.Terminal.Say($"  {what}: {key}");
            }
        }

        private static string CountOf (int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";
    }
}
