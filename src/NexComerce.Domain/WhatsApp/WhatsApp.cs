using NexComerce.Domain.Common;

namespace NexComerce.Domain.WhatsApp;

/// <summary>Independent WhatsApp Business (Meta Cloud API) connection for each tenant.</summary>
public class WhatsAppAccount : TenantEntity
{
    public string? WabaId { get; set; }
    public string? PhoneNumberId { get; set; }
    public string? DisplayPhoneNumber { get; set; }
    public string? AccessToken { get; set; }
    public string VerifyToken { get; set; } = Guid.NewGuid().ToString("N");
    public string? AppSecret { get; set; }
    public bool IsEnabled { get; set; }
    public bool AiEnabled { get; set; } = true;
    public string? AiModel { get; set; }
    public string WelcomeMessage { get; set; } =
        "¡Hola! 👋 Gracias por escribir a {negocio}. Soy tu asistente virtual y puedo ayudarte con productos, precios, horarios y pedidos.";
    public string FallbackMessage { get; set; } =
        "No encontré una respuesta exacta. Un miembro del equipo te responderá muy pronto. 🙌";
    public string HandoffMessage { get; set; } =
        "Te estoy conectando con un asesor humano. Por favor espera un momento. 👤";
    public string? BusinessHoursText { get; set; }
    public string? LocationText { get; set; }
    public string? PaymentMethodsText { get; set; }
    public string? ServicesText { get; set; }
    public string? SystemPrompt { get; set; }
    public bool AutoReplyEnabled { get; set; } = true;
    public bool ProductLookupEnabled { get; set; } = true;
    public DateTime? ConnectedAt { get; set; }

    // ── Asistente IA ────────────────────────────────────────────────────────
    /// <summary>Encrypted API key of the AI provider. Falls back to the server key when empty.</summary>
    public string? AiApiKey { get; set; }
    public string? AiProvider { get; set; } = "openai";
    public string? AiBaseUrl { get; set; }
    public decimal AiTemperature { get; set; } = 0.3m;
    public int AiMaxTokens { get; set; } = 350;
    public string? AiLanguage { get; set; } = "es";
    public string? AiTone { get; set; }
    public bool AiFallbackToHuman { get; set; } = true;

    // ── Seguridad anti-bloqueo ──────────────────────────────────────────────
    public bool Respect24HourWindow { get; set; } = true;
    public int AutomatedRepliesPerHour { get; set; } = 25;
    public string OptOutKeywords { get; set; } = "baja,stop,no molestar,cancelar,no escribir,no gracias";
    public string HandoffKeywords { get; set; } = "asesor,humano,persona real,agente,vendedor,hablar con alguien,atencion al cliente";
    public string OptOutMessage { get; set; } =
        "Listo, no enviaremos más mensajes automáticos. Si necesitas algo, escríbenos y con gusto te ayudamos. 💜";

    // ── Menú / carta ────────────────────────────────────────────────────────
    public bool MenuEnabled { get; set; } = true;
    public bool SendMenuPdf { get; set; }
    public string? MenuPdfUrl { get; set; }
    public string? MenuPdfFileName { get; set; }
    public string? MenuPdfToken { get; set; }
    public byte[]? MenuPdfContent { get; set; }
    public string? MenuPdfCaption { get; set; } = "Este es nuestro menú 📋 ¿Qué te gustaría pedir?";
}

public class WhatsAppContact : TenantEntity
{
    public string WaId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public Guid? CustomerId { get; set; }
    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastInboundAt { get; set; }
    public int UnreadCount { get; set; }
    public bool IsBlocked { get; set; }
    public DateTime? OptedOutAt { get; set; }
    public string? OptOutReason { get; set; }
    public string? AvatarUrl { get; set; }
}

public class Conversation : TenantEntity
{
    public Guid ContactId { get; set; }
    public Guid? AssignedUserId { get; set; }
    public string? AssignedUserName { get; set; }
    public ConversationStatus Status { get; set; } = ConversationStatus.Bot;
    public string? LastMessagePreview { get; set; }
    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;
    public int MessageCount { get; set; }
    public string? Tags { get; set; }

    public WhatsAppContact? Contact { get; set; }
    public ICollection<Message> Messages { get; set; } = [];
}

public class Message : TenantEntity
{
    public Guid ConversationId { get; set; }
    public MessageDirection Direction { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? Type { get; set; } = "text";
    public string? MediaUrl { get; set; }
    public string? Status { get; set; }
    public DateTime? StatusUpdatedAt { get; set; }
    public string? FailureReason { get; set; }
    public bool IsAutomated { get; set; }
    public string? Intent { get; set; }
    public Guid? SentByUserId { get; set; }
    public string? SentByName { get; set; }
    public string? ExternalId { get; set; }

    public Conversation? Conversation { get; set; }
}

public class WhatsAppFaq : TenantEntity
{
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string? Keywords { get; set; }
    public int Priority { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Menu category (e.g. Entradas, Platos fuertes, Bebidas) configured for the bot.</summary>
public class MenuCategory : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Position { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<MenuItem> Items { get; set; } = [];
}

public class MenuItem : TenantEntity
{
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int Position { get; set; }
    public string? Tags { get; set; }
    public MenuCategory? Category { get; set; }
}
