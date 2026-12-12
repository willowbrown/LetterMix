namespace LetterMix;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // the splash shows while the word lists load; pass --nosplash to skip it
        bool splashOn = !args.Contains("--nosplash");
        SplashForm? splash = null;
        if (splashOn) { splash = new SplashForm(); splash.Show(); splash.Refresh(); Application.DoEvents(); }

        var main = new MainForm();
        splash?.SetProgress(0.6f);
        splash?.Finish(2.0f);
        Application.Run(main);
    }
}
