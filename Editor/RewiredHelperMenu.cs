namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Single source of truth for the Tools > Wagenheimer > Rewired Helper menu layout. Priorities leave a gap of
    /// more than 10 between groups so Unity draws a separator between them.
    /// </summary>
    internal static class RewiredHelperMenu
    {
        public const string Root = "Tools/Wagenheimer/Rewired Helper";

        // Entry points
        public const string Dashboard = Root + "/Dashboard...";
        public const int DashboardPriority = 27;
        public const string VerifySetup = Root + "/Verify Setup...";
        public const int VerifySetupPriority = 28;

        // Setup/ (create what is missing)
        private const string SetupGroup = Root + "/Setup/";
        public const string SetUpEverything = SetupGroup + "Set Up Everything (fix all)";
        public const int SetUpEverythingPriority = 46;
        public const string CreateInputManager = SetupGroup + "Create Rewired Input Manager";
        public const int CreateInputManagerPriority = 47;
        public const string CreateEventSystem = SetupGroup + "Create Rewired Event System";
        public const int CreateEventSystemPriority = 48;
        public const string CreateOnScreenKeyboard = SetupGroup + "Create On-Screen Keyboard";
        public const int CreateOnScreenKeyboardPriority = 49;
        public const string CreateControllerHints = SetupGroup + "Create Controller Hints Panel";
        public const int CreateControllerHintsPriority = 50;
        public const string EnsureAndroidGlyphs = SetupGroup + "Ensure Android Remote Glyphs";
        public const int EnsureAndroidGlyphsPriority = 51;
        public const string CreateUiActions = SetupGroup + "Create Rewired UI Actions (menu navigation)";
        public const int CreateUiActionsPriority = 52;
        public const string CreateControllerHelp = SetupGroup + "Create Controller Help Dialog (old format)";
        public const int CreateControllerHelpPriority = 53;

        // Fix/ (repair existing wiring)
        private const string FixGroup = Root + "/Fix/";
        public const string FixCursorWiring = FixGroup + "Verify && Fix Game Cursor Wiring";
        public const int FixCursorWiringPriority = 67;
        public const string RemoveDuplicateEventSystems = FixGroup + "Remove Duplicate Event Systems (All Scenes)";
        public const int RemoveDuplicateEventSystemsPriority = 68;
        public const string FixRewiredInputModule = FixGroup + "Patch Rewired Input Module (ReInput not initialized)";
        public const int FixRewiredInputModulePriority = 69;

        // Migrate/ (legacy projects)
        private const string MigrateGroup = Root + "/Migrate/";
        public const string MigrateLegacyComponent = MigrateGroup + "Legacy RewiredHelper Component...";
        public const int MigrateLegacyComponentPriority = 87;
        public const string MigrateLegacyDialog = MigrateGroup + "Legacy Dialog (delete old Dialog.cs)";
        public const int MigrateLegacyDialogPriority = 88;
        public const string MigrateLegacyMainInput = MigrateGroup + "Legacy Escape && Return Input (MainBase / Main)...";
        public const int MigrateLegacyMainInputPriority = 89;
        public const string MigrateLegacyComponents = MigrateGroup + "Legacy Escape/Return Components (delete old copies)";
        public const int MigrateLegacyComponentsPriority = 90;
        public const string MigrateControllerHelp = MigrateGroup + "Controller Help Dialog to Hints Panel...";
        public const int MigrateControllerHelpPriority = 91;

        // Utilities and links
        public const string ResetWindowPosition = Root + "/Reset Window Position";
        public const int ResetWindowPositionPriority = 117;
        public const string IntegrationGuide = Root + "/Integration Guide (README)";
        public const int IntegrationGuidePriority = 127;
        public const string ReportIssue = Root + "/Report Issue";
        public const int ReportIssuePriority = 128;
        public const string CheckForUpdates = Root + "/Check for Updates...";
        public const int CheckForUpdatesPriority = 137;
    }
}
