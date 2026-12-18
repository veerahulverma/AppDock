namespace AppDock
{
    public record CatalogApp(string Id, string Name, string Url, string Category, string Color, string UserAgent = "", string Note = null);

    /// <summary>Popular apps that have a web version, ready to add with one click.</summary>
    static class Catalog
    {
        public static readonly string[] Categories =
            { "Messaging", "Social", "Email", "Productivity", "Meetings", "AI", "Developer", "Media", "Business" };

        const string C = "chrome"; // use a Chrome browser identity (needed by Google sign-in and some others)

        public static readonly CatalogApp[] Apps =
        {
            // Messaging
            new("whatsapp", "WhatsApp", "https://web.whatsapp.com", "Messaging", "#25D366"),
            new("whatsapp-business", "WhatsApp Business", "https://web.whatsapp.com", "Messaging", "#128C7E", "", "Separate business account"),
            new("telegram", "Telegram", "https://web.telegram.org/a/", "Messaging", "#229ED9"),
            new("messenger", "Messenger", "https://www.messenger.com", "Messaging", "#0084FF"),
            new("instagram-dm", "Instagram Direct", "https://www.instagram.com/direct/inbox/", "Messaging", "#E1306C"),
            new("discord", "Discord", "https://discord.com/app", "Messaging", "#5865F2"),
            new("slack", "Slack", "https://app.slack.com/client", "Messaging", "#4A154B"),
            new("teams", "Microsoft Teams", "https://teams.microsoft.com", "Messaging", "#6264A7"),
            new("google-messages", "Google Messages", "https://messages.google.com/web", "Messaging", "#1A73E8", C, "SMS from your Android phone"),
            new("google-chat", "Google Chat", "https://mail.google.com/chat/", "Messaging", "#00AC47", C),
            new("linkedin-messages", "LinkedIn Messages", "https://www.linkedin.com/messaging/", "Messaging", "#0A66C2"),
            new("x-messages", "X Messages", "https://x.com/messages", "Messaging", "#111111"),
            new("snapchat", "Snapchat", "https://web.snapchat.com", "Messaging", "#F7D600"),
            new("wechat", "WeChat", "https://web.wechat.com", "Messaging", "#07C160"),
            new("element", "Element (Matrix)", "https://app.element.io", "Messaging", "#0DBD8B"),
            new("wire", "Wire", "https://app.wire.com", "Messaging", "#1D1D1F"),
            new("threema", "Threema Web", "https://web.threema.ch", "Messaging", "#05A63F"),
            new("zalo", "Zalo", "https://chat.zalo.me", "Messaging", "#0068FF"),
            new("zoho-cliq", "Zoho Cliq", "https://cliq.zoho.com", "Messaging", "#0A84FF"),
            new("rocketchat", "Rocket.Chat", "https://open.rocket.chat", "Messaging", "#F5455C", "", "Change to your server's address"),
            new("mattermost", "Mattermost", "https://community.mattermost.com", "Messaging", "#0058CC", "", "Change to your server's address"),
            new("chatwork", "Chatwork", "https://www.chatwork.com/login.php", "Messaging", "#E54C2E"),
            new("google-voice", "Google Voice", "https://voice.google.com", "Messaging", "#34A853", C),

            // Social
            new("x", "X (Twitter)", "https://x.com", "Social", "#111111"),
            new("facebook", "Facebook", "https://www.facebook.com", "Social", "#1877F2"),
            new("instagram", "Instagram", "https://www.instagram.com", "Social", "#E1306C"),
            new("linkedin", "LinkedIn", "https://www.linkedin.com", "Social", "#0A66C2"),
            new("threads", "Threads", "https://www.threads.com", "Social", "#111111"),
            new("reddit", "Reddit", "https://www.reddit.com", "Social", "#FF4500"),
            new("bluesky", "Bluesky", "https://bsky.app", "Social", "#1185FE"),
            new("mastodon", "Mastodon", "https://mastodon.social", "Social", "#6364FF"),
            new("youtube", "YouTube", "https://www.youtube.com", "Social", "#FF0000"),
            new("tiktok", "TikTok", "https://www.tiktok.com", "Social", "#111111"),
            new("pinterest", "Pinterest", "https://www.pinterest.com", "Social", "#E60023"),
            new("tumblr", "Tumblr", "https://www.tumblr.com", "Social", "#36465D"),
            new("quora", "Quora", "https://www.quora.com", "Social", "#B92B27"),
            new("medium", "Medium", "https://medium.com", "Social", "#111111"),
            new("producthunt", "Product Hunt", "https://www.producthunt.com", "Social", "#DA552F"),
            new("vk", "VK", "https://vk.com", "Social", "#0077FF"),
            new("meta-business", "Meta Business Suite", "https://business.facebook.com", "Social", "#0866FF"),

            // Email
            new("gmail", "Gmail", "https://mail.google.com", "Email", "#EA4335", C),
            new("outlook", "Outlook", "https://outlook.live.com/mail/", "Email", "#0078D4"),
            new("outlook-work", "Outlook (work/school)", "https://outlook.office.com/mail/", "Email", "#0F6CBD"),
            new("yahoo-mail", "Yahoo Mail", "https://mail.yahoo.com", "Email", "#6001D2"),
            new("proton-mail", "Proton Mail", "https://mail.proton.me", "Email", "#6D4AFF"),
            new("zoho-mail", "Zoho Mail", "https://mail.zoho.com", "Email", "#E42527"),
            new("icloud-mail", "iCloud Mail", "https://www.icloud.com/mail", "Email", "#3693F3"),
            new("fastmail", "Fastmail", "https://app.fastmail.com", "Email", "#0067B9"),
            new("tuta", "Tuta Mail", "https://app.tuta.com", "Email", "#850122"),
            new("hey", "HEY", "https://app.hey.com", "Email", "#5522FA"),
            new("aol-mail", "AOL Mail", "https://mail.aol.com", "Email", "#31459B"),
            new("gmx", "GMX Mail", "https://www.gmx.com", "Email", "#1C449B"),

            // Productivity
            new("notion", "Notion", "https://www.notion.so", "Productivity", "#111111"),
            new("google-calendar", "Google Calendar", "https://calendar.google.com", "Productivity", "#4285F4", C),
            new("google-drive", "Google Drive", "https://drive.google.com", "Productivity", "#0F9D58", C),
            new("google-docs", "Google Docs", "https://docs.google.com", "Productivity", "#4285F4", C),
            new("google-sheets", "Google Sheets", "https://docs.google.com/spreadsheets/", "Productivity", "#0F9D58", C),
            new("google-keep", "Google Keep", "https://keep.google.com", "Productivity", "#FBBC04", C),
            new("microsoft-365", "Microsoft 365", "https://www.office.com", "Productivity", "#D83B01"),
            new("outlook-calendar", "Outlook Calendar", "https://outlook.live.com/calendar/", "Productivity", "#0078D4"),
            new("onedrive", "OneDrive", "https://onedrive.live.com", "Productivity", "#0078D4"),
            new("microsoft-todo", "Microsoft To Do", "https://to-do.office.com", "Productivity", "#2564CF"),
            new("onenote", "OneNote", "https://www.onenote.com/notebooks", "Productivity", "#7719AA"),
            new("trello", "Trello", "https://trello.com", "Productivity", "#0079BF"),
            new("asana", "Asana", "https://app.asana.com", "Productivity", "#F06A6A"),
            new("clickup", "ClickUp", "https://app.clickup.com", "Productivity", "#7B68EE"),
            new("monday", "monday.com", "https://auth.monday.com/login", "Productivity", "#FF3D57"),
            new("jira", "Jira", "https://id.atlassian.com/login", "Productivity", "#0052CC"),
            new("linear", "Linear", "https://linear.app", "Productivity", "#5E6AD2"),
            new("todoist", "Todoist", "https://app.todoist.com", "Productivity", "#E44332"),
            new("ticktick", "TickTick", "https://ticktick.com/webapp", "Productivity", "#4772FA"),
            new("dropbox", "Dropbox", "https://www.dropbox.com/home", "Productivity", "#0061FF"),
            new("evernote", "Evernote", "https://www.evernote.com/client/web", "Productivity", "#00A82D"),
            new("airtable", "Airtable", "https://airtable.com", "Productivity", "#18BFFF"),
            new("miro", "Miro", "https://miro.com/app/dashboard/", "Productivity", "#FFD02F"),
            new("figma", "Figma", "https://www.figma.com/files", "Productivity", "#F24E1E"),
            new("canva", "Canva", "https://www.canva.com", "Productivity", "#00C4CC"),
            new("basecamp", "Basecamp", "https://launchpad.37signals.com", "Productivity", "#1D2D35"),

            // Meetings
            new("zoom", "Zoom", "https://app.zoom.us/wc", "Meetings", "#2D8CFF"),
            new("google-meet", "Google Meet", "https://meet.google.com", "Meetings", "#00897B", C),
            new("webex", "Webex", "https://web.webex.com", "Meetings", "#00BCEB"),
            new("calendly", "Calendly", "https://calendly.com/app", "Meetings", "#006BFF"),

            // AI
            new("chatgpt", "ChatGPT", "https://chatgpt.com", "AI", "#10A37F"),
            new("claude", "Claude", "https://claude.ai", "AI", "#D97757"),
            new("gemini", "Gemini", "https://gemini.google.com", "AI", "#4285F4", C),
            new("copilot", "Microsoft Copilot", "https://copilot.microsoft.com", "AI", "#0078D4"),
            new("perplexity", "Perplexity", "https://www.perplexity.ai", "AI", "#20808D"),
            new("deepseek", "DeepSeek", "https://chat.deepseek.com", "AI", "#4D6BFE"),
            new("grok", "Grok", "https://grok.com", "AI", "#111111"),
            new("mistral", "Le Chat (Mistral)", "https://chat.mistral.ai", "AI", "#FA520F"),
            new("meta-ai", "Meta AI", "https://www.meta.ai", "AI", "#0668E1"),
            new("notebooklm", "NotebookLM", "https://notebooklm.google.com", "AI", "#3C4043", C),

            // Developer
            new("github", "GitHub", "https://github.com", "Developer", "#181717"),
            new("gitlab", "GitLab", "https://gitlab.com", "Developer", "#FC6D26"),
            new("bitbucket", "Bitbucket", "https://bitbucket.org", "Developer", "#0052CC"),
            new("stackoverflow", "Stack Overflow", "https://stackoverflow.com", "Developer", "#F58025"),
            new("vercel", "Vercel", "https://vercel.com/dashboard", "Developer", "#111111"),
            new("netlify", "Netlify", "https://app.netlify.com", "Developer", "#00C7B7"),
            new("cloudflare", "Cloudflare", "https://dash.cloudflare.com", "Developer", "#F38020"),
            new("aws", "AWS Console", "https://console.aws.amazon.com", "Developer", "#FF9900"),
            new("azure", "Azure Portal", "https://portal.azure.com", "Developer", "#0078D4"),
            new("google-cloud", "Google Cloud", "https://console.cloud.google.com", "Developer", "#4285F4", C),
            new("firebase", "Firebase", "https://console.firebase.google.com", "Developer", "#FFCA28", C),
            new("supabase", "Supabase", "https://supabase.com/dashboard", "Developer", "#3ECF8E"),
            new("sentry", "Sentry", "https://sentry.io", "Developer", "#362D59"),
            new("replit", "Replit", "https://replit.com", "Developer", "#F26207"),
            new("codepen", "CodePen", "https://codepen.io", "Developer", "#111111"),

            // Media
            new("spotify", "Spotify", "https://open.spotify.com", "Media", "#1DB954"),
            new("youtube-music", "YouTube Music", "https://music.youtube.com", "Media", "#FF0000"),
            new("apple-music", "Apple Music", "https://music.apple.com", "Media", "#FA243C"),
            new("soundcloud", "SoundCloud", "https://soundcloud.com", "Media", "#FF5500"),
            new("deezer", "Deezer", "https://www.deezer.com", "Media", "#A238FF"),
            new("tidal", "TIDAL", "https://listen.tidal.com", "Media", "#111111"),
            new("twitch", "Twitch", "https://www.twitch.tv", "Media", "#9146FF"),
            new("pocket-casts", "Pocket Casts", "https://play.pocketcasts.com", "Media", "#F43E37"),

            // Business
            new("hubspot", "HubSpot", "https://app.hubspot.com", "Business", "#FF7A59"),
            new("salesforce", "Salesforce", "https://login.salesforce.com", "Business", "#00A1E0"),
            new("zendesk", "Zendesk", "https://www.zendesk.com/login/", "Business", "#03363D"),
            new("freshdesk", "Freshdesk", "https://freshdesk.com/login", "Business", "#25C16F"),
            new("intercom", "Intercom", "https://app.intercom.com", "Business", "#1F8DED"),
            new("shopify", "Shopify Admin", "https://admin.shopify.com", "Business", "#95BF47"),
            new("stripe", "Stripe Dashboard", "https://dashboard.stripe.com", "Business", "#635BFF"),
            new("google-analytics", "Google Analytics", "https://analytics.google.com", "Business", "#E37400", C),
            new("mailchimp", "Mailchimp", "https://login.mailchimp.com", "Business", "#FFE01B"),
            new("buffer", "Buffer", "https://publish.buffer.com", "Business", "#168EEA"),
            new("hootsuite", "Hootsuite", "https://hootsuite.com/dashboard", "Business", "#143059"),
            new("zoho-crm", "Zoho CRM", "https://crm.zoho.com", "Business", "#E42527"),
        };
    }
}
