using System;
using System.IO;
using System.Linq;

namespace Vocab
{
    // Command-line switches that run the built-in test suites (test build only).
    internal static class SelfTests
    {
        // Explanation language for tests; the edition without AI has no language list.
        public static LanguageChoice Language(string code)
        {
            return new LanguageChoice { Code = code, Name = code, Native = code };
        }

        public static int? Run(string[] args)
        {
            if (args.Length == 0)
                return null;
            string mode = args[0];
            string output = args.Length > 1 ? args[1] : null;

            if (mode.StartsWith("--migration-test="))
                return NativeTests.MigrationTest(mode.Substring("--migration-test=".Length));
            if (mode == "--self-test")
                return NativeTests.Run(output ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-output"));
            if (output == null)
                return null;

            switch (mode)
            {
                case "--ui-test": return UIRegressionTests.Run(output);
                case "--fixes-test": return BugFixTests.Run(output);
                case "--boards-test": return BoardsTests.Run(output);
                case "--editing-test": return EditingTests.Run(output, args.Length > 2 ? int.Parse(args[2]) : 1);
                case "--navigation-test": return NavigationTests.Run(output, args.Length > 2 ? args[2] : "table");
                case "--boards-png-test": return BoardsPngTests.Run(output);
                case "--boards-design-test": return BoardsDesignTests.Run(output);
                case "--screenshots": return Showcase.Run(output);
                default: return null;
            }
        }
    }
}
