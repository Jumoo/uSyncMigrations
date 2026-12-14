namespace uSync.Migrations.Engine;

/// <summary>
///  property editor aliases we know about when analysing legacy files.
/// </summary>
/// <remarks>
///  strings, not Umbraco constants, so this has no Umbraco dependency.
/// </remarks>
public static class SyncEditorAliases
{
    /// <summary>
    ///  these are the 'safe' editors that we don't have to upgrade (we *think*)
    ///  we will need to check that some of these don't need upgrading is some circumstances,
    /// </summary>
    public static readonly string[] Safe = [
        "Umbraco.TextArea",
        "Umbraco.TextBox",
        "Umbraco.Label",
        "Umbraco.TrueFalse",
        "Umbraco.Integer",
        "Umbraco.Decimal",
        "Umbraco.DateTime",
        "Umbraco.MultiUrlPicker",
        "Umbraco.ListView",
        "Umbraco.MemberPicker",
        "Umbraco.MemberGroupPicker",
        "Umbraco.ImageCropper",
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
