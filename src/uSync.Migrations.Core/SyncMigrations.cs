using UmbConstants = Umbraco.Cms.Core.Constants;

namespace uSync.Migrations.Core;

public static class SyncMigrations
{

    /// <summary>
    ///  legacy property editor names,
    /// </summary>
    /// <remarks>
    ///  saved for prosperity should they be removed from the core.
    /// </remarks>
    public static class SyncLegacyTypes
    {
        public const string NestedContent = "Umbraco.NestedContent";
        public const string OurNestedContent = "Our.Umbraco.NestedContent";
        public const string Grid = "Umbraco.Grid";
        public const string MediaPicker = "Umbraco.MediaPicker";
        public const string MediaPicker2 = "Umbraco.MediaPicker2";
        public const string MultipleMediaPicker = "Umbraco.MultipleMediaPicker";
    }

    /// <summary>
    ///  editor aliases we know about when analysing a legacy folder.
    /// </summary>
    public static class SyncEditorAliases
    {
        /// <summary>
        ///  these are the 'safe' editors that we don't have to upgrade (we *think*)
        ///  we will need to check that some of these don't need upgrading is some circumstances,
        /// </summary>
        public static readonly string[] Safe = [
            UmbConstants.PropertyEditors.Aliases.TextArea,
            UmbConstants.PropertyEditors.Aliases.TextBox,
            UmbConstants.PropertyEditors.Aliases.Label,
            UmbConstants.PropertyEditors.Aliases.Boolean,
            UmbConstants.PropertyEditors.Aliases.Integer,
            UmbConstants.PropertyEditors.Aliases.Decimal,
            UmbConstants.PropertyEditors.Aliases.DateTime,
            UmbConstants.PropertyEditors.Aliases.MultiUrlPicker,
            UmbConstants.PropertyEditors.Aliases.ListView,
            UmbConstants.PropertyEditors.Aliases.MemberPicker,
            UmbConstants.PropertyEditors.Aliases.MemberGroupPicker,
            UmbConstants.PropertyEditors.Aliases.ImageCropper,
        ];

        /// <summary>
        ///  editors that the v13 edition of uSync.Migrations has a migrator for,
        ///  that this version doesn't (yet).
        /// </summary>
        /// <remarks>
        ///  these are mostly v7 editors, if we find them in a folder and there is no
        ///  serializer for them in this site, we point people at the v13 edition.
        /// </remarks>
        public static readonly string[] V13EditionOnly = [
            "Imulus.Archetype",
            "Imulus.UrlPicker",
            "Imulus.UrlPicker2",
            "RJP.MultiUrlPicker",
            "Our.Umbraco.StackedContent",
            "Terratype",
            "Crumpled.MarkdownEditor",
            "Umbraco.RelatedLinks",
            "Umbraco.RelatedLinks2",
            "Umbraco.ContentPickerAlias",
            "Umbraco.ContentPicker2",
            "Umbraco.MediaPicker2",
            "Umbraco.MemberPicker2",
            "Umbraco.MultiNodeTreePicker2",
            "Umbraco.ColorPickerAlias",
            "Umbraco.DropDown",
            "Umbraco.Date",
            "Umbraco.NoEdit",
            "Umbraco.TinyMCEv3",
            "Umbraco.TextboxMultiple",
        ];
    }
}
