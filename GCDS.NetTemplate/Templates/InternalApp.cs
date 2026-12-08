using GCDS.NetTemplate.Components;
using System.Diagnostics;
using System.Reflection;

namespace GCDS.NetTemplate.Templates
{
    public class InternalApp(TemplateSettings settings, HttpContext context) 
        : TemplateBase(settings, context), ITemplateCommon
    {
        /// <summary>
        /// Loading all the configurations for the header component
        /// </summary>
        public ExtAppHeader? Header { get; set; }
        // satisfy interface, needed for layout
        ISlotHeader? ITemplateCommon.Header => Header; 

        /// <summary>
        /// Loading all the configurations for the footer component
        /// </summary>
        public GcdsFooter Footer { get; set; } = new GcdsFooter();

        /// <summary>
        /// Preload side navigation properties
        /// </summary>
        public ISlotSideNav? SideNav { get; set; }

        /// <summary>
        /// Apply a last modified date or version number
        /// Will automatically grab the version from your dll.
        /// </summary>
        public GcdsDateModified DateModified { get; set; } = new GcdsDateModified()
        {
            // get the version number of the project that started (implemented this package) and trim any trailing zeros from the version
            Text = FormatVersion(
                FileVersionInfo.GetVersionInfo(Assembly.GetEntryAssembly()?.Location ?? string.Empty).FileVersion,
                settings.VersionAlwaysShowMinor),
            Type = GcdsDateModified.DateModifiedType.version
        };

        /// <summary>
        /// Trims trailing zero segments from a version string (e.g. "1.2.0.0" becomes "1.2").
        /// When <paramref name="alwaysShowMinor"/> is true, the major and minor segments are always kept (e.g. "1.0.0.0" becomes "1.0").
        /// </summary>
        public static string FormatVersion(string? version, bool alwaysShowMinor = false)
        {
            var parts = (version ?? string.Empty).Split('.').ToList();
            var minParts = alwaysShowMinor ? 2 : 0;
            while (parts.Count > minParts && parts[^1] == "0")
                parts.RemoveAt(parts.Count - 1);
            return string.Join(".", parts);
        }

        public string LangToggleHref { get; set; } = "";
        public override void SetLanguageToggleHref(string href)
            => LangToggleHref = href ?? throw new ArgumentNullException(nameof(href));

        public InternalApp Initialize(string pageTitle, string siteTitle)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(siteTitle);
            return Initialize(pageTitle, new ExtSiteTitle { Text = siteTitle });
        }
        public InternalApp Initialize(string pageTitle, ExtSiteTitle siteTitle)
        {
            base.Initialize(pageTitle);
            ArgumentNullException.ThrowIfNull(siteTitle);
            Header = new ExtAppHeader {
                AppHeaderTop = new ExtAppHeaderTop
                {
                    LanguageToggle = new GcdsLangToggle { Href = LangToggleHref },
                    SiteTitle = siteTitle
                }
            };
            return this;
        }        
    }
}
