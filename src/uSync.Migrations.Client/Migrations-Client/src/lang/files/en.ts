export default {
  usyncmigrations: {
    tab: "Migrate",
    title: "uSync.Migrations",
    description: "Migrate your uSync files to the latest version.",
    foundDescription:
      "<p>We found uSync files from an older site in <code>{0}</code>.</p><p>Run <strong>Analyse</strong> to see what's in them and what will happen to each property editor, then <strong>Upgrade</strong> and <strong>Import</strong>.</p>",

    // getting started (no legacy files yet)
    getStartedHeadline: "Migrate a site to this version of Umbraco",
    getStartedIntro:
      "uSync.Migrations takes the uSync files from an older Umbraco site (8 - 16), converts them to work with this version, and imports them. Here's how it works:",
    stepExport:
      "<strong>Export from the old site.</strong> In uSync on the old site, run a <em>Clean export</em> of everything (settings and content), then download the zip, or copy the <code>uSync</code> folder.",
    stepBring:
      "<strong>Bring the files here.</strong> Upload the zip below, or copy the old <code>uSync/v8</code> or <code>uSync/v9</code> folder into this site's <code>uSync</code> folder.",
    stepAnalyse:
      "<strong>Analyse.</strong> See what's in the files, and which property editors will be migrated, which are fine as they are, and which need attention.",
    stepUpgrade:
      "<strong>Upgrade.</strong> Converts the files and copies them into <code>{0}</code>. Anything already in there is backed up first.",
    stepImport:
      "<strong>Import.</strong> Imports the settings (doctypes, datatypes) and then the content.",
    stepExportClean:
      "<strong>Clean export.</strong> When you're happy, run a clean export in uSync, so the files on disk match the migrated site.",

    uploadHeadline: "Upload a uSync zip",
    uploadFile: "uSync export zip",
    uploadReplace: "Replace (and back up) any legacy files already on the site",
    uploadButton: "Upload",
    uploadNewButton: "Upload new files",
    uploadNewHeadline: "Upload newer files",
    uploadNewDescription:
      "<p>Swap the files in <code>{0}</code> for a newer export from the old site. With <strong>Replace</strong> ticked, the files there now are moved to a backup folder first.</p>",

    copyHeadline: "Or copy the folder",
    copyDescription:
      "<p>If you can get to the files on disk, copy the old site's <code>uSync/v9</code> folder (Umbraco 9 - 13) or <code>uSync/v8</code> folder (Umbraco 8) into this site's <code>uSync</code> folder, keeping the folder name.</p><p>When it's there, check again and the migration steps will appear.</p>",
    copyCheckAgain: "Check again",

    customFolders:
      "<strong>Custom uSync folders.</strong> uSync on this site isn't using the default folders, so we won't look for old uSync folders automatically. Set the uSync folders back to the defaults to migrate.",

    versionSevenHeadline: "Umbraco 7 files found",
    versionSevenDescription:
      "Umbraco 7 uSync files (the <code>uSync/data</code> folder) use a different format, and this version of uSync.Migrations can't convert them. Use the <a href='https://github.com/Jumoo/uSync.Migrations/tree/main' target='_blank' rel='noopener'>v13 edition of uSync.Migrations</a> to migrate them to an Umbraco 13 site first, then bring the <code>uSync/v9</code> folder from that site here.",

    ignoredHeadline: "Ignored folders",
    ignoredDescription:
      "These folders were marked as ignored, so they aren't offered for migration. Restore a folder to migrate it.",
    ignoredRestore: "Restore",

    // analysis
    inventoryHeadline: "What's in the files",
    inventoryEditor: "Property editor",
    inventoryStatus: "Migration",
    inventoryUsage: "Used by",
    inventoryDetail: "Details",
    inventoryUsageValue: "{0} datatypes, {1} properties",
    inventoryAllGood:
      "Every property editor in these files either has a migrator, or will import as it is.",
    inventoryNeedsV13:
      "{0} property editor(s) can only be migrated by the v13 edition of uSync.Migrations. Migrate to Umbraco 13 with that first, then bring the files here.",
    inventoryUnknown:
      "{0} property editor(s) have no migrator and aren't installed on this site. Install the package that provides them, or add a migrator, or their values may not import.",

    statusSafe: "As is",
    statusConverted: "Converted",
    statusUpdated: "Updated",
    statusNeedsV13Edition: "Needs v13 edition",
    statusUnknown: "Unknown",
    statusUnchecked: "Not checked",
    statusDetailSafe: "Imports without changes",
    statusDetailNeedsV13Edition:
      "Migrate to Umbraco 13 with the v13 edition of uSync.Migrations first",
    statusDetailUnknown: "No migrator, and not installed on this site",
    statusDetailUnchecked: "Not checked against a site",

    resultsHeadline: "Results",

    analyseButton: "Analyse",
    importButton: "Import",

    upgradeHeadline: "Upgrade",
    upgradeDescription:
      "Upgrade this folder to the new format, this will move all files from the old {0} folder to the {1} folder and update the file formats to be compatible with the latest version of uSync.",
    upgradeButton: "Upgrade",
    ignoreHeadline: "Ignore",
    ignoreDescription: "Ignore the {0} folder and continue.",
    ignoreButton: "Ignore",
    ignoreConfirmHeadline: "Ignore legacy folder?",
    ignoreConfirmMessage:
      "Are you sure you want to ignore the legacy folder? You can restore it later from this tab.",

    upgradeConfirmHeadline: "Upgrade legacy folder?",
    upgradeConfirmMessage:
      "This will move all files from the old folder to the latest version folder and update the file formats to be compatible with the latest version of uSync.",

    migrationCompleteHeadline: "Migration Complete",
    migrationCompleteDescription: `<p>The migration process has completed successfully. You can now close this dialog and continue using the application.</p>
      <p>It's recommended to review the migrated items to ensure everything has been transferred correctly.</p>
      <p>The uSync files on disk have been imported to your site, but these files do not respresent the latest stage of your site,
       data in them is being migrated as part of the import</p>
       <p>Once you are happy with the migrated data, you should run a clean export to get uSync files that represent the current state of your site.</p>
      `,
  },
};
