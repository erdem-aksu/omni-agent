using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace OmniAgent.Agents.Plugins;

public class AgentTelegramPlugin : BaseAgentPlugin, IAgentTelegramPlugin, IAgentEventSourcePlugin
{
    public string BotToken => Configuration.GetValueOrDefaultAs<string>("BotToken") ?? string.Empty;
    public bool AllowPrivateMessages => Configuration.GetValueOrDefaultAs<bool>("AllowPrivateMessages");
    public List<string> AllowedGroups => Configuration.GetValueOrDefaultAs<List<string>>("AllowedGroups") ?? [];

    private TelegramBotClient? _telegramClient;
    private CancellationTokenSource? _cancelSource;

    private readonly MessageType[] _knownMessageTypes =
    [
        MessageType.Text,
        MessageType.Photo,
        MessageType.Document,
        MessageType.Video,
        MessageType.Audio,
        MessageType.Sticker,
        MessageType.Animation,
        MessageType.Voice,
        MessageType.VideoNote
    ];

    private readonly SemaphoreSlim _messageSemaphore = new(10);

    public async Task SendMessageAsync(
        long chatId,
        string text,
        [Description("Optional message ID to reply to.")]
        int? replyToMessageId = null,
        [Description("Text parsing mode: 'none' for plain text (default), 'markdown' for legacy Markdown, 'html' for HTML, 'markdownv2' for valid Telegram MarkdownV2 syntax.")]
        string parseMode = "none")
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var mode = ParseModeFromString(parseMode);
        if (mode == ParseMode.MarkdownV2)
        {
            text = TelegramMarkdownV2Escaper.SelectiveEscapeMarkdownV2(text);
        }

        await _telegramClient.SendMessage(
            chatId: chatId,
            text: text,
            parseMode: mode,
            replyParameters: replyToMessageId,
            linkPreviewOptions: new LinkPreviewOptions
            {
                IsDisabled = false
            }
        );
    }

    public async Task SendMediaAsync(
        long chatId,
        [Description("The source of the media, such as a URL, file ID, or base64-encoded string.")]
        string mediaSource,
        [Description("The type of the media source: 'url' for URLs, 'fileid' for Telegram file IDs, or 'base64' for base64-encoded data.")]
        string mediaSourceType,
        [Description("The type of media to send, e.g., 'photo', 'video', 'animation', 'document', 'audio'.")]
        string mediaType,
        [Description("Optional filename with extension to help Telegram identify the media type (e.g., 'animation.gif', 'video.mp4'). Only used for base64 sources.")]
        string? fileName = null,
        string? caption = null,
        [Description("Optional message ID to reply to.")]
        int? replyToMessageId = null,
        [Description("Text parsing mode for caption: 'none' for plain text (default), 'markdown' for legacy Markdown, 'html' for HTML, 'markdownv2' for valid Telegram MarkdownV2 syntax.")]
        string parseMode = "none")
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        InputFile inputFile;
        switch (mediaSourceType.ToLowerInvariant())
        {
            case "fileid":
                inputFile = new InputFileId(mediaSource);
                break;
            case "base64":
                byte[] fileBytes;
                try
                {
                    fileBytes = Convert.FromBase64String(mediaSource);
                }
                catch (FormatException)
                {
                    throw new ArgumentException("Invalid base64 string provided", nameof(mediaSource));
                }

                var stream = new MemoryStream(fileBytes);
                inputFile = fileName != null
                    ? new InputFileStream(stream, fileName)
                    : new InputFileStream(stream);
                break;
            default:
                inputFile = new InputFileUrl(mediaSource);
                break;
        }

        var replyParams = replyToMessageId.HasValue ? new ReplyParameters { MessageId = replyToMessageId.Value } : null;

        var mode = ParseModeFromString(parseMode);
        if (mode == ParseMode.MarkdownV2 && !string.IsNullOrEmpty(caption))
        {
            caption = TelegramMarkdownV2Escaper.SelectiveEscapeMarkdownV2(caption);
        }

        switch (mediaType.ToLowerInvariant())
        {
            case "photo":
            case "image":
                await _telegramClient.SendPhoto(
                    chatId: chatId,
                    photo: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "video":
                await _telegramClient.SendVideo(
                    chatId: chatId,
                    video: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "animation":
            case "gif":
                await _telegramClient.SendAnimation(
                    chatId: chatId,
                    animation: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "document":
            case "file":
                await _telegramClient.SendDocument(
                    chatId: chatId,
                    document: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "audio":
                await _telegramClient.SendAudio(
                    chatId: chatId,
                    audio: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            default:
                throw new ArgumentException($"Unsupported media type: {mediaType}", nameof(mediaType));
        }
    }

    public async Task SendMediaStreamAsync(
        long chatId,
        [Description("The media data as a byte array.")]
        byte[] mediaBytes,
        [Description("The type of media to send, e.g., 'photo', 'video', 'animation', 'document', 'audio'.")]
        string mediaType,
        [Description("Optional filename with extension to help Telegram identify the media type (e.g., 'animation.gif', 'video.mp4'). If not provided, Telegram will attempt auto-detection.")]
        string? fileName = null,
        string? caption = null,
        [Description("Optional message ID to reply to.")]
        int? replyToMessageId = null,
        [Description("Text parsing mode for caption: 'none' for plain text (default), 'markdown' for legacy Markdown, 'html' for HTML, 'markdownv2' for valid Telegram MarkdownV2 syntax.")]
        string parseMode = "none")
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var stream = new MemoryStream(mediaBytes);
        var inputFile = fileName != null
            ? new InputFileStream(stream, fileName)
            : new InputFileStream(stream);

        var replyParams = replyToMessageId.HasValue ? new ReplyParameters { MessageId = replyToMessageId.Value } : null;

        var mode = ParseModeFromString(parseMode);
        if (mode == ParseMode.MarkdownV2 && !string.IsNullOrEmpty(caption))
        {
            caption = TelegramMarkdownV2Escaper.SelectiveEscapeMarkdownV2(caption);
        }

        switch (mediaType.ToLowerInvariant())
        {
            case "photo":
            case "image":
                await _telegramClient.SendPhoto(
                    chatId: chatId,
                    photo: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "video":
                await _telegramClient.SendVideo(
                    chatId: chatId,
                    video: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "animation":
            case "gif":
                await _telegramClient.SendAnimation(
                    chatId: chatId,
                    animation: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "document":
            case "file":
                await _telegramClient.SendDocument(
                    chatId: chatId,
                    document: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            case "audio":
                await _telegramClient.SendAudio(
                    chatId: chatId,
                    audio: inputFile,
                    caption: caption,
                    parseMode: mode,
                    replyParameters: replyParams
                );
                break;
            default:
                throw new ArgumentException($"Unsupported media type: {mediaType}", nameof(mediaType));
        }
    }

    public async Task SendChatActionAsync(
        long chatId,
        [Description("The chat action: 'typing', 'upload_photo', 'upload_video', or 'upload_document'")]
        string action)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var chatAction = action.ToLowerInvariant() switch
        {
            "typing" => ChatAction.Typing,
            "upload_photo" => ChatAction.UploadPhoto,
            "upload_video" => ChatAction.UploadVideo,
            "upload_document" => ChatAction.UploadDocument,
            _ => throw new ArgumentException($"Unsupported chat action: {action}. Supported actions: typing, upload_photo, upload_video, upload_document", nameof(action))
        };

        await _telegramClient.SendChatAction(chatId, chatAction);
    }

    public async Task<string> BanUserAsync(
        long chatId,
        long userId,
        string reason,
        [Description("User mention, can be @username or FirstName etc.")]
        string? userMention = null)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.BanChatMember(chatId, userId);
        var displayName = userMention ?? "User";
        return $"{displayName} has been banned from the chat\nReason: {reason}";
    }

    public async Task<string> KickUserAsync(
        long chatId,
        long userId,
        string reason,
        [Description("User mention, can be @username or FirstName etc.")]
        string? userMention = null)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.BanChatMember(chatId, userId);
        await _telegramClient.UnbanChatMember(chatId, userId);

        var displayName = userMention ?? "User";
        return $"{displayName} has been kicked from the chat\nReason: {reason}";
    }

    public async Task<string> MuteUserAsync(
        long chatId,
        long userId,
        [Description("The duration in minutes to mute the user (1-40320).")]
        int minutes,
        string reason,
        [Description("User mention, can be @username or FirstName etc.")]
        string? userMention = null)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        minutes = Math.Clamp(minutes, 1, 40320);
        var untilDate = DateTime.UtcNow.AddMinutes(minutes);

        await _telegramClient.RestrictChatMember(
            chatId: chatId,
            userId: userId,
            permissions: new ChatPermissions
            {
                CanSendMessages = false,
                CanSendAudios = false,
                CanSendDocuments = false,
                CanSendPhotos = false,
                CanSendVideos = false,
                CanSendVideoNotes = false,
                CanSendVoiceNotes = false,
                CanSendPolls = false,
                CanSendOtherMessages = false,
                CanAddWebPagePreviews = false,
                CanChangeInfo = false,
                CanInviteUsers = false,
                CanPinMessages = false,
                CanManageTopics = false
            },
            untilDate: untilDate
        );

        var displayName = userMention ?? "User";
        return $"{displayName} has been muted for {minutes} minutes\nReason: {reason}";
    }

    public async Task<string> DeleteMessageAsync(
        long chatId,
        long messageId,
        string reason,
        [Description("User mention, can be @username or FirstName etc.")]
        string? userMention = null)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.DeleteMessage(chatId, (int) messageId);

        var displayName = userMention ?? "User";
        return $"Message from {displayName} has been deleted\nReason: {reason}";
    }

    public async Task<string> WarnUserAsync(
        long chatId,
        long userId,
        [Description("The warning message text.")]
        string message,
        [Description("The reason for the warning.")]
        string reason,
        [Description("Text parsing mode: 'none' for plain text (default), 'markdown' for legacy Markdown, 'html' for HTML, 'markdownv2' for valid Telegram MarkdownV2 syntax.")]
        string parseMode = "none",
        [Description("User mention, can be @username or FirstName etc.")]
        string? userMention = null)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var mode = ParseModeFromString(parseMode);
        var warningText = mode switch
        {
            ParseMode.None => "WARNING",
            ParseMode.Markdown => "**WARNING**",
            ParseMode.Html => "<b>WARNING</b>",
            ParseMode.MarkdownV2 => "*WARNING*",
            _ => "WARNING"
        };
        var displayName = userMention ?? "User";

        var warningMessage = $"⚠️ {warningText}: {displayName}, {message}";

        if (mode == ParseMode.MarkdownV2)
        {
            warningMessage = TelegramMarkdownV2Escaper.SelectiveEscapeMarkdownV2(warningMessage);
        }

        await _telegramClient.SendMessage(
            chatId: chatId,
            text: warningMessage,
            parseMode: mode,
            linkPreviewOptions: new LinkPreviewOptions
            {
                IsDisabled = false
            }
        );

        return $"{displayName} has been warned\nReason: {reason}";
    }

    public async Task<Dictionary<string, string>> GetChatInfoAsync(long chatId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var chat = await _telegramClient.GetChat(chatId);
        return new Dictionary<string, string>
        {
            { "Id", chat.Id.ToString() },
            { "Type", chat.Type.ToString() },
            { "Title", chat.Title ?? "" },
            { "Username", chat.Username ?? "" },
            { "Description", chat.Description ?? "" },
            { "InviteLink", chat.InviteLink ?? "" },
            { "MemberCount", "0" }
        };
    }

    public async Task<Dictionary<string, string>> GetUserInfoAsync(long userId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var user = await _telegramClient.GetChatMember(userId, userId);
        return new Dictionary<string, string>
        {
            { "Id", user.User.Id.ToString() },
            { "Username", user.User.Username ?? "" },
            { "FirstName", user.User.FirstName },
            { "LastName", user.User.LastName ?? "" },
            { "IsBot", user.User.IsBot.ToString() },
            { "Status", user.Status.ToString() }
        };
    }

    public async Task<List<Dictionary<string, string>>> GetChatMembersAsync(long chatId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        var members = await _telegramClient.GetChatAdministrators(chatId);
        return members.Select(
                m => new Dictionary<string, string>
                {
                    { "UserId", m.User.Id.ToString() },
                    { "Username", m.User.Username ?? "" },
                    { "FirstName", m.User.FirstName },
                    { "LastName", m.User.LastName ?? "" },
                    { "Status", m.Status.ToString() }
                }
            )
            .ToList();
    }

    public async Task PinMessageAsync(long chatId, long messageId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.PinChatMessage(chatId, (int) messageId);
    }

    public async Task UnpinMessageAsync(long chatId, long messageId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.UnpinChatMessage(chatId, (int) messageId);
    }

    public async Task LeaveChatAsync(long chatId)
    {
        if (_telegramClient == null)
        {
            throw new InvalidOperationException("Telegram client is not initialized");
        }

        await _telegramClient.LeaveChat(chatId);
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(SendMessageAsync, "SendMessage", "Sends a message to a chat, optionally replying to a specific message. Supports text parsing modes: 'none' (plain, default), 'markdown', 'html', 'markdownv2' for valid Telegram MarkdownV2 syntax."),
            Kernel.CreateFunctionFromMethod(SendMediaAsync, "SendMedia", "Sends media (photo, video, animation, document, audio) to a chat with optional caption. Media source type can be 'url', 'fileid', or 'base64'. Optional filename parameter helps Telegram identify media type for base64 sources. Supports caption parsing modes: 'none' (plain, default), 'markdown', 'html', 'markdownv2' for valid Telegram MarkdownV2 syntax."),
            Kernel.CreateFunctionFromMethod(SendMediaStreamAsync, "SendMediaStream", "Sends media (photo, video, animation, document, audio) to a chat with optional caption using byte array data. Optional filename parameter helps Telegram identify media type. Supports caption parsing modes: 'none' (plain, default), 'markdown', 'html', 'markdownv2' for valid Telegram MarkdownV2 syntax."),
            Kernel.CreateFunctionFromMethod(SendChatActionAsync, "SendChatAction", "Shows activity indicators in Telegram chat. Supported actions: 'typing', 'upload_photo', 'upload_video', 'upload_document'"),
            Kernel.CreateFunctionFromMethod(BanUserAsync, "BanUser", "Bans a user from the chat"),
            Kernel.CreateFunctionFromMethod(KickUserAsync, "KickUser", "Kicks a user from the chat"),
            Kernel.CreateFunctionFromMethod(MuteUserAsync, "MuteUser", "Mutes a user for a specified duration"),
            Kernel.CreateFunctionFromMethod(DeleteMessageAsync, "DeleteMessage", "Deletes a message"),
            Kernel.CreateFunctionFromMethod(WarnUserAsync, "WarnUser", "Warns a user with a formatted message. Supports text parsing modes: 'none' (plain, default), 'markdown', 'html', 'markdownv2' for valid Telegram MarkdownV2 syntax."),
            Kernel.CreateFunctionFromMethod(GetChatInfoAsync, "GetChatInfo", "Gets information about a chat"),
            Kernel.CreateFunctionFromMethod(GetUserInfoAsync, "GetUserInfo", "Gets information about a user"),
            Kernel.CreateFunctionFromMethod(GetChatMembersAsync, "GetChatMembers", "Gets administrators of a chat"),
            Kernel.CreateFunctionFromMethod(PinMessageAsync, "PinMessage", "Pins a message in a chat"),
            Kernel.CreateFunctionFromMethod(UnpinMessageAsync, "UnpinMessage", "Unpins a message in a chat"),
            Kernel.CreateFunctionFromMethod(LeaveChatAsync, "LeaveChat", "Leaves a chat")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(BotToken))
        {
            throw new InvalidOperationException("Bot token is not configured");
        }

        _telegramClient = new TelegramBotClient(BotToken);
        _cancelSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var me = await _telegramClient.GetMe(cancellationToken);
        var startTime = DateTime.UtcNow;

        _telegramClient.StartReceiving(
            updateHandler: async (_, update, token) =>
            {
                var message = update.Message;
                if (update.Type != UpdateType.Message || message?.From == null || !_knownMessageTypes.Contains(message.Type))
                {
                    return;
                }

                if (message.Date < startTime)
                {
                    return;
                }

                if (message.Type == MessageType.Text && string.IsNullOrEmpty(message.Text))
                {
                    return;
                }

                if (message.Chat.Type == ChatType.Private && !AllowPrivateMessages)
                {
                    return;
                }

                if (AllowedGroups.Count > 0 && !AllowedGroups.Contains(message.Chat.Id.ToString()))
                {
                    return;
                }

                if (!await _messageSemaphore.WaitAsync(0, token))
                {
                    return;
                }

                var eventData = new Dictionary<string, string?>
                {
                    { "BotId", me.Id.ToString() },
                    { "BotUsername", me.Username },
                    { "ChatId", message.Chat.Id.ToString() },
                    { "ChatType", message.Chat.Type.ToString() },
                    { "UserId", message.From.Id.ToString() },
                    { "Username", message.From.Username },
                    { "FirstName", message.From.FirstName },
                    { "LastName", message.From.LastName },
                    { "IsBot", message.From.IsBot.ToString() },
                    { "MessageId", message.MessageId.ToString() },
                    { "MessageType", message.Type.ToString() },
                    { "MessageText", message.Text ?? message.Caption ?? "" },
                    { "MessageDate", message.Date.ToString("o") },
                    { "RepliedToMessageId", message.ReplyToMessage?.MessageId.ToString() },
                    { "RepliedToUserId", message.ReplyToMessage?.From?.Id.ToString() },
                    { "RepliedToUsername", message.ReplyToMessage?.From?.Username },
                    { "RepliedToFirstName", message.ReplyToMessage?.From?.FirstName },
                    { "RepliedToLastName", message.ReplyToMessage?.From?.LastName },
                    { "RepliedToMessageType", message.ReplyToMessage?.Type != null && _knownMessageTypes.Contains(message.ReplyToMessage.Type) ? message.ReplyToMessage.Type.ToString() : null },
                    { "RepliedToMessageText", message.ReplyToMessage?.Text ?? message.ReplyToMessage?.Caption ?? "" },
                    { "RepliedToUserIsBot", message.ReplyToMessage?.From?.IsBot.ToString() },
                    { "FileId", null },
                    { "MentionedUsernames", null },
                    { "Commands", null },
                    { "CustomEmojis", null }
                };

                if (message.Photo is { Length: > 0 })
                {
                    eventData["FileId"] = string.Join(",", message.Photo.Select(p => p.FileId));
                }
                else if (message.Document != null)
                {
                    eventData["FileId"] = message.Document.FileId;
                }
                else if (message.Video != null)
                {
                    eventData["FileId"] = message.Video.FileId;
                }
                else if (message.Audio != null)
                {
                    eventData["FileId"] = message.Audio.FileId;
                }
                else if (message.Sticker != null)
                {
                    eventData["FileId"] = message.Sticker.FileId;
                }
                else if (message.Animation != null)
                {
                    eventData["FileId"] = message.Animation.FileId;
                }
                else if (message.Voice != null)
                {
                    eventData["FileId"] = message.Voice.FileId;
                }
                else if (message.VideoNote != null)
                {
                    eventData["FileId"] = message.VideoNote.FileId;
                }

                if (message.Entities is { Length: > 0 })
                {
                    var mentions = new List<string>();
                    var commands = new List<string>();
                    var customEmojis = new List<string>();

                    foreach (var entity in message.Entities)
                    {
                        switch (entity.Type)
                        {
                            case MessageEntityType.Mention:
                            {
                                var mentionText = message.Text?.Substring(entity.Offset, entity.Length);
                                if (mentionText?.StartsWith('@') == true)
                                {
                                    var username = mentionText[1..];
                                    mentions.Add(username);
                                }

                                break;
                            }
                            case MessageEntityType.BotCommand:
                            {
                                var commandText = message.Text?.Substring(entity.Offset, entity.Length);
                                if (commandText?.StartsWith('/') == true)
                                {
                                    commands.Add(commandText);
                                }

                                break;
                            }
                            case MessageEntityType.CustomEmoji:
                            {
                                var emojiText = message.Text?.Substring(entity.Offset, entity.Length);
                                customEmojis.Add($"{emojiText}:{entity.CustomEmojiId}");
                                break;
                            }
                        }
                    }

                    if (mentions.Count > 0)
                    {
                        eventData["MentionedUsernames"] = string.Join(",", mentions);
                    }

                    if (commands.Count > 0)
                    {
                        eventData["Commands"] = string.Join(",", commands);
                    }

                    if (customEmojis.Count > 0)
                    {
                        eventData["CustomEmojis"] = string.Join(",", customEmojis);
                    }
                }

                try
                {
                    await eventPublisher.PublishEventWithResponseAsync("TelegramMessageReceived", eventData, token).ConfigureAwait(false);
                }
                finally
                {
                    try
                    {
                        _messageSemaphore.Release();
                    }
                    catch
                    {
                        // ignore
                    }
                }
            },
            errorHandler: async (_, _, _) => { await Task.CompletedTask; },
            receiverOptions: new ReceiverOptions
            {
                AllowedUpdates = [UpdateType.Message]
            },
            cancellationToken: _cancelSource.Token
        );
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        if (_cancelSource != null)
        {
            await _cancelSource.CancelAsync();
        }

        _telegramClient = null;
        _messageSemaphore.Dispose();
    }

    private static ParseMode ParseModeFromString(string parseMode)
    {
        return parseMode.ToLowerInvariant() switch
        {
            "markdown" => ParseMode.Markdown,
            "html" => ParseMode.Html,
            "markdownv2" => ParseMode.MarkdownV2,
            _ => ParseMode.None
        };
    }
}

public static class TelegramMarkdownV2Escaper
{
    public static string SelectiveEscapeMarkdownV2(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var sb = new StringBuilder();
        bool inBold = false, inItalic = false, inUnderline = false, inStrikethrough = false, inSpoiler = false, inCode = false, inPre = false, inLinkText = false, inLinkUrl = false, inEmojiText = false, inEmojiUrl = false, inBlockquote = false, inExpandableBlockquote = false;
        var preBackticks = 0;
        var i = 0;

        while (i < text.Length)
        {
            var c = text[i];
            var next = i + 1 < text.Length ? text[i + 1] : '\0';

            if (inCode)
            {
                if (c == '\\')
                {
                    sb.Append('\\');
                }

                sb.Append(c);
                if (c == '`' && (i == 0 || text[i - 1] != '\\'))
                {
                    inCode = false;
                }

                i++;
                continue;
            }

            if (inPre)
            {
                if (c == '\\')
                {
                    sb.Append('\\');
                }

                sb.Append(c);
                // Check for closing ```
                if (c == '`' && preBackticks >= 3)
                {
                    var count = 0;
                    for (var j = i; j >= Math.Max(0, i - 2); j--)
                    {
                        if (text[j] == '`')
                        {
                            count++;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (count == 3)
                    {
                        inPre = false;
                        preBackticks = 0;
                    }
                }

                i++;
                continue;
            }

            if (inLinkUrl || inEmojiUrl)
            {
                if (c == ')' && (i == 0 || text[i - 1] != '\\'))
                {
                    inLinkUrl = false;
                    inEmojiUrl = false;
                }
                else if (c is '\\' or ')')
                {
                    sb.Append('\\');
                }

                sb.Append(c);
                i++;
                continue;
            }

            if (inLinkText || inEmojiText)
            {
                if (c == ']' && next == '(' && (i == 0 || text[i - 1] != '\\'))
                {
                    inLinkText = false;
                    inEmojiText = false;
                    sb.Append(c);
                    inLinkUrl = true;
                    sb.Append(next);
                    i += 2;
                    continue;
                }

                // Escape special chars in link text: \ ] and .
                if (c is '\\' or ']' or '.')
                {
                    sb.Append('\\');
                }

                sb.Append(c);

                i++;
                continue;
            }

            // Check for markup starts
            if (c == '*' && !inBold)
            {
                if (next == '*')
                {
                    sb.Append(@"\*\*");
                    i++;
                }
                else if (next != ' ')
                {
                    var hasClose = false;
                    for (var j = i + 1; j < text.Length; j++)
                    {
                        if (text[j] == '*' && !IsEscaped(text, j))
                        {
                            hasClose = true;
                            break;
                        }
                    }

                    if (hasClose)
                    {
                        inBold = true;
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append("\\*");
                    }
                }
                else
                {
                    sb.Append("\\*");
                }
            }
            else if (c == '*' && inBold)
            {
                inBold = false;
                sb.Append(c);
            }
            else if (c == '_' && !inItalic && !inUnderline)
            {
                if (next == '_')
                {
                    var count = 2;
                    var k = i + 2;
                    while (k < text.Length && text[k] == '_')
                    {
                        count++;
                        k++;
                    }

                    if (count == 2)
                    {
                        var hasClose = false;
                        for (var j = i + 2; j < text.Length - 1; j++)
                        {
                            if (text[j] == '_' && text[j + 1] == '_' && !IsEscaped(text, j) && !IsEscaped(text, j + 1))
                            {
                                if (j > i + 2 && text[j - 1] == '_')
                                {
                                    continue;
                                }

                                hasClose = true;
                                break;
                            }
                        }

                        if (hasClose)
                        {
                            inUnderline = true;
                            sb.Append("__");
                        }
                        else
                        {
                            sb.Append(@"\_\_");
                        }

                        i++;
                    }
                    else
                    {
                        sb.Append(string.Concat(Enumerable.Repeat("\\_", count)));
                        i += count - 1;
                    }
                }
                else if (next != ' ')
                {
                    var hasClose = false;
                    for (var j = i + 1; j < text.Length; j++)
                    {
                        if (text[j] == '_' && !IsEscaped(text, j))
                        {
                            hasClose = true;
                            break;
                        }
                    }

                    if (hasClose)
                    {
                        inItalic = true;
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append("\\_");
                    }
                }
                else
                {
                    sb.Append("\\_");
                }
            }
            else if (c == '_' && inItalic)
            {
                inItalic = false;
                sb.Append(c);
            }
            else if (c == '_' && inUnderline && next == '_')
            {
                if (i + 2 < text.Length && text[i + 2] == '_')
                {
                    sb.Append("_\\_");
                    i += 2;
                }
                else
                {
                    inUnderline = false;
                    sb.Append("__");
                    i++;
                }
            }
            else if (c == '_' && inUnderline)
            {
                // Single _ inside underline should be escaped
                sb.Append("\\_");
            }
            else if (c == '~' && !inStrikethrough)
            {
                if (next == '~')
                {
                    sb.Append(@"\~\~");
                    i++;
                }
                else if (next != ' ')
                {
                    var hasClose = false;
                    for (var j = i + 1; j < text.Length; j++)
                    {
                        if (text[j] == '~' && !IsEscaped(text, j))
                        {
                            hasClose = true;
                            break;
                        }
                    }

                    if (hasClose)
                    {
                        inStrikethrough = true;
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append("\\~");
                    }
                }
                else
                {
                    sb.Append("\\~");
                }
            }
            else if (c == '~' && inStrikethrough)
            {
                inStrikethrough = false;
                sb.Append(c);
            }
            else if (c == '|' && next == '|' && !inSpoiler && !inExpandableBlockquote)
            {
                var hasClose = false;
                for (var j = i + 2; j < text.Length - 1; j++)
                {
                    if (text[j] == '|' && text[j + 1] == '|' && !IsEscaped(text, j) && !IsEscaped(text, j + 1))
                    {
                        hasClose = true;
                        break;
                    }
                }

                if (hasClose)
                {
                    inSpoiler = true;
                    sb.Append("||");
                }
                else
                {
                    sb.Append(@"\|\|");
                }

                i++;
            }
            else if (c == '|' && inSpoiler && next == '|')
            {
                inSpoiler = false;
                sb.Append("||");
                i++;
            }
            else if (c == '`' && !inCode)
            {
                if (next == '`' && i + 2 < text.Length && text[i + 2] == '`')
                {
                    var hasClose = false;
                    for (var j = i + 3; j < text.Length - 2; j++)
                    {
                        if (text[j] == '`' && text[j + 1] == '`' && text[j + 2] == '`' && !IsEscaped(text, j) && !IsEscaped(text, j + 1) && !IsEscaped(text, j + 2))
                        {
                            hasClose = true;
                            break;
                        }
                    }

                    if (hasClose)
                    {
                        inPre = true;
                        preBackticks = 3;
                        sb.Append("```");
                    }
                    else
                    {
                        sb.Append(@"\`\`\`");
                    }

                    i += 2;
                }
                else
                {
                    var hasClose = false;
                    for (var j = i + 1; j < text.Length; j++)
                    {
                        if (text[j] == '`' && !IsEscaped(text, j))
                        {
                            hasClose = true;
                            break;
                        }
                    }

                    if (hasClose)
                    {
                        inCode = true;
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append("\\`");
                    }
                }
            }
            else if (c == '[' && !inLinkText && !inEmojiText)
            {
                var hasClose = false;
                for (var j = i + 1; j < text.Length - 1; j++)
                {
                    if (text[j] == ']' && text[j + 1] == '(' && !IsEscaped(text, j))
                    {
                        hasClose = true;
                        break;
                    }
                }

                if (hasClose)
                {
                    if (i > 0 && text[i - 1] == '!')
                    {
                        inEmojiText = true;
                    }
                    else
                    {
                        inLinkText = true;
                    }

                    sb.Append(c);
                }
                else
                {
                    if (i > 0 && text[i - 1] == '!')
                    {
                        sb.Append(@"\!\[");
                    }
                    else
                    {
                        sb.Append("\\[");
                    }
                }
            }
            else if (c == '>' && !inBlockquote)
            {
                if (next == '|' && i + 2 < text.Length && text[i + 2] == '|')
                {
                    inExpandableBlockquote = true;
                    sb.Append(">||");
                    i += 2;
                }
                else if (text.IndexOf('\n', i + 1) != -1 || text.Length - i - 1 > 8)
                {
                    inBlockquote = true;
                    sb.Append(c);
                }
                else
                {
                    sb.Append("\\>");
                }
            }
            else if (c == '\n' && (inBlockquote || inExpandableBlockquote))
            {
                sb.Append(c);
                if (next == '>')
                {
                    // Don't add prefix, next line already starts with >
                }
                else
                {
                    // End blockquote if next line doesn't start with >
                    inBlockquote = false;
                    inExpandableBlockquote = false;
                }
            }
            else
            {
                // Not a markup delimiter, escape if special and not in markup
                if (!inBold && !inItalic && !inUnderline && !inStrikethrough && !inSpoiler && !inCode && !inPre && !inLinkText && !inLinkUrl && !inEmojiText && !inEmojiUrl && !inBlockquote && !inExpandableBlockquote)
                {
                    if ("_*[]()~`>#+-=|{}!.\\".Contains(c) && !(c == '!' && next == '['))
                    {
                        sb.Append('\\');
                    }
                }
                else if ((inBold || inItalic || inStrikethrough || inSpoiler) && !inUnderline)
                {
                    // Inside markup (but not underline), escape special chars that could start nested markup
                    // But don't escape _ if it's followed by another _ (that's valid underline markup)
                    if (c == '_' && next != '_')
                    {
                        sb.Append('\\');
                    }
                    else if (c is '*' or '~' or '|' or '[' or '(' or ')' or '`' or '>' or '#' or '+' or '-' or '=' or '{' or '}' or '.' or '!' or '\\')
                    {
                        sb.Append('\\');
                    }
                }

                sb.Append(c);
            }

            i++;
        }

        return sb.ToString();
    }

    private static bool IsEscaped(string text, int pos)
    {
        int count = 0;
        for (int k = pos - 1; k >= 0 && text[k] == '\\'; k--)
        {
            count++;
        }

        return count % 2 == 1;
    }
}