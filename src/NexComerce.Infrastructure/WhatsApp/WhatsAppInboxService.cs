using Microsoft.EntityFrameworkCore;
using NexComerce.Domain.Common;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Tenancy;

namespace NexComerce.Infrastructure.WhatsApp;

/// <summary>Ingests inbound WhatsApp Cloud API messages and produces automated replies.</summary>
public sealed class WhatsAppInboxService(AppDbContext db, WhatsAppBot bot, WhatsAppSender sender, ITenantContext tenantContext)
{
    public async Task<bool> ProcessInboundAsync(string phoneNumberId, string waId, string? profileName,
        string text, string? externalId, CancellationToken ct = default)
    {
        var account = await db.WhatsAppAccounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.PhoneNumberId == phoneNumberId && a.IsEnabled, ct);
        if (account is null) return false;

        tenantContext.SetTenant(account.TenantId);
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == account.TenantId, ct);
        if (tenant is null) return false;

        // Meta retries webhooks: never process the same external message twice.
        if (!string.IsNullOrWhiteSpace(externalId) &&
            await db.Messages.IgnoreQueryFilters().AnyAsync(m => m.ExternalId == externalId, ct))
            return true;

        var now = DateTime.UtcNow;
        var contact = await db.WhatsAppContacts.FirstOrDefaultAsync(c => c.WaId == waId, ct);
        if (contact is null)
        {
            contact = new WhatsAppContact
            {
                WaId = waId,
                Phone = waId,
                Name = string.IsNullOrWhiteSpace(profileName) ? waId : profileName,
                LastMessageAt = now,
                LastInboundAt = now
            };
            db.WhatsAppContacts.Add(contact);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(profileName) && string.IsNullOrWhiteSpace(contact.Name))
                contact.Name = profileName;
            contact.LastInboundAt = now;
        }

        var conversation = await db.Conversations
            .Where(c => c.ContactId == contact.Id && c.Status != ConversationStatus.Closed)
            .OrderByDescending(c => c.LastMessageAt)
            .FirstOrDefaultAsync(ct);
        if (conversation is null)
        {
            conversation = new Conversation
            {
                ContactId = contact.Id,
                Status = ConversationStatus.Bot,
                LastMessageAt = now,
                LastMessagePreview = text
            };
            db.Conversations.Add(conversation);
        }

        db.Messages.Add(new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Inbound,
            Body = string.IsNullOrWhiteSpace(text) ? "[mensaje no compatible]" : text,
            Type = "text",
            Status = "received",
            StatusUpdatedAt = now,
            ExternalId = externalId
        });

        contact.LastMessageAt = now;
        contact.UnreadCount += 1;
        conversation.LastMessageAt = now;
        conversation.LastMessagePreview = text;
        conversation.MessageCount += 1;

        // The customer already opted out: keep the message in the inbox, never auto-reply again.
        if (contact.OptedOutAt is not null)
        {
            await db.SaveChangesAsync(ct);
            return true;
        }

        var normalized = WhatsAppBot.Normalize(text ?? string.Empty);
        if (WhatsAppBot.IsOptOut(normalized, account))
        {
            contact.OptedOutAt = now;
            contact.OptOutReason = text;
            contact.IsBlocked = true;

            if (!string.IsNullOrWhiteSpace(account.OptOutMessage))
            {
                var send = await sender.SendTextAsync(account, waId, account.OptOutMessage, ct);
                db.Messages.Add(new Message
                {
                    ConversationId = conversation.Id,
                    Direction = MessageDirection.Outbound,
                    Body = account.OptOutMessage,
                    IsAutomated = true,
                    Intent = "opt_out",
                    Status = StatusOf(send),
                    StatusUpdatedAt = DateTime.UtcNow,
                    FailureReason = send.Error,
                    ExternalId = send.ExternalId
                });
                conversation.MessageCount += 1;
                conversation.LastMessagePreview = account.OptOutMessage;
                conversation.LastMessageAt = DateTime.UtcNow;
            }

            await db.SaveChangesAsync(ct);
            return true;
        }

        if (!account.AutoReplyEnabled || conversation.Status == ConversationStatus.Human)
        {
            await db.SaveChangesAsync(ct);
            return true;
        }

        // Anti-flood: stop automated replies when a contact reaches the hourly cap.
        if (account.AutomatedRepliesPerHour > 0)
        {
            var since = now.AddHours(-1);
            var conversationIds = await db.Conversations.Where(c => c.ContactId == contact.Id)
                .Select(c => c.Id).ToListAsync(ct);
            var automatedCount = await db.Messages.IgnoreQueryFilters().CountAsync(m =>
                m.TenantId == account.TenantId && m.IsAutomated &&
                m.Direction == MessageDirection.Outbound && m.CreatedAt >= since &&
                conversationIds.Contains(m.ConversationId), ct);
            if (automatedCount >= account.AutomatedRepliesPerHour)
            {
                await db.SaveChangesAsync(ct);
                return true;
            }
        }

        var result = await bot.HandleAsync(account, tenant, text ?? string.Empty, conversation.Id, ct);
        var isDocument = !string.IsNullOrWhiteSpace(result.DocumentUrl);
        var sendResult = isDocument
            ? await sender.SendDocumentAsync(account, waId, result.DocumentUrl!, result.DocumentFileName ?? "menu.pdf", result.Reply, ct)
            : await sender.SendTextAsync(account, waId, result.Reply, ct);

        db.Messages.Add(new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Outbound,
            Body = result.Reply,
            Type = isDocument ? "document" : "text",
            MediaUrl = isDocument ? result.DocumentUrl : null,
            IsAutomated = true,
            Intent = result.Intent,
            Status = StatusOf(sendResult),
            StatusUpdatedAt = DateTime.UtcNow,
            FailureReason = sendResult.Error,
            ExternalId = sendResult.ExternalId
        });
        conversation.MessageCount += 1;
        conversation.LastMessageAt = DateTime.UtcNow;
        conversation.LastMessagePreview = result.Reply;
        if (result.Handoff)
        {
            conversation.Status = ConversationStatus.Human;
            conversation.Tags = "handoff";
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<(Message? Message, string? Error, bool Simulated)> SendReplyAsync(Conversation conversation, string body,
        Guid? userId, string? userName, CancellationToken ct = default)
    {
        var account = await db.WhatsAppAccounts.FirstOrDefaultAsync(a => a.IsEnabled, ct);
        var contact = await db.WhatsAppContacts.FirstOrDefaultAsync(c => c.Id == conversation.ContactId, ct);
        if (contact is null) return (null, "Contacto no encontrado.", false);

        var send = account is null
            ? new SendResult(false, true, null, null)
            : await sender.SendTextAsync(account, contact.WaId, body, ct);

        var message = new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Outbound,
            Body = body,
            IsAutomated = false,
            Status = send.Simulated ? "simulated" : send.Sent ? "sent" : "failed",
            StatusUpdatedAt = DateTime.UtcNow,
            FailureReason = send.Error,
            SentByUserId = userId,
            SentByName = userName,
            ExternalId = send.ExternalId
        };
        db.Messages.Add(message);
        conversation.LastMessagePreview = body;
        conversation.LastMessageAt = DateTime.UtcNow;
        conversation.MessageCount += 1;
        if (conversation.Status == ConversationStatus.Bot)
        {
            conversation.Status = ConversationStatus.Human;
            conversation.AssignedUserId = userId;
            conversation.AssignedUserName = userName;
        }
        contact.UnreadCount = 0;
        await db.SaveChangesAsync(ct);
        return (message, send.Error, send.Simulated);
    }

    public async Task<(Message? Message, string? Error, bool Simulated)> SendAutomatedAsync(Conversation conversation, string body,
        string intent, CancellationToken ct = default)
    {
        var account = await db.WhatsAppAccounts.FirstOrDefaultAsync(a => a.IsEnabled, ct);
        var contact = await db.WhatsAppContacts.FirstOrDefaultAsync(c => c.Id == conversation.ContactId, ct);
        if (contact is null) return (null, "Contacto no encontrado.", false);

        // Never send automated follow-ups to someone who asked to stop receiving messages.
        if (contact.OptedOutAt is not null)
            return (null, "El contacto pidió no recibir mensajes automáticos.", false);

        // Anti-blocking: free-form automated messages are only allowed inside the
        // 24-hour customer service window (the customer must have written recently).
        if (account is not null && account.Respect24HourWindow)
        {
            var lastInbound = contact.LastInboundAt ?? contact.LastMessageAt;
            if (lastInbound < DateTime.UtcNow.AddHours(-24))
                return (null, "Fuera de la ventana de 24 horas: usa una plantilla aprobada por Meta.", false);
        }

        var send = account is null
            ? new SendResult(false, true, null, null)
            : await sender.SendTextAsync(account, contact.WaId, body, ct);

        var message = new Message
        {
            ConversationId = conversation.Id,
            Direction = MessageDirection.Outbound,
            Body = body,
            IsAutomated = true,
            Intent = intent,
            Status = StatusOf(send),
            StatusUpdatedAt = DateTime.UtcNow,
            FailureReason = send.Error,
            ExternalId = send.ExternalId
        };
        db.Messages.Add(message);
        conversation.LastMessagePreview = body;
        conversation.LastMessageAt = DateTime.UtcNow;
        conversation.MessageCount += 1;
        await db.SaveChangesAsync(ct);
        return (message, send.Error, send.Simulated);
    }

    private static string StatusOf(SendResult send) =>
        send.Simulated ? "simulated" : send.Sent ? "sent" : "failed";
}
