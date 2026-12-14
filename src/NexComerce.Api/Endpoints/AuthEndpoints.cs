using Microsoft.EntityFrameworkCore;
using NexComerce.Api.Contracts;
using NexComerce.Api.Infrastructure;
using NexComerce.Domain.Audit;
using NexComerce.Domain.Billing;
using NexComerce.Domain.Catalog;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;
using NexComerce.Infrastructure.Tenancy;

namespace NexComerce.Api.Endpoints;

public static class AuthEndpoints
{
    // Verified against on unknown emails so response time does not reveal whether an account exists.
    private static readonly Lazy<string> DummyHash = new(() => PasswordHasher.Hash("nexcomerce-timing-guard"));

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth").RequireRateLimiting("auth");

        // ── Registration ────────────────────────────────────────────────────
        group.MapPost("/register", async (RegisterRequest request, AppDbContext db, JwtTokenService tokens,
            AuthSessionService sessions, AuthCookieService cookies, IEmailSender email, EmailOptions emailOptions,
            ITenantContext tenantContext, IConfiguration config, HttpContext http) =>
        {
            var businessName = Guard.Require(request.BusinessName, "El nombre del negocio es obligatorio.");
            var fullName = Guard.Require(request.FullName, "Tu nombre es obligatorio.");
            var emailAddress = NormalizeEmail(request.Email);
            ValidatePassword(request.Password);

            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == emailAddress))
                throw new ApiException("Ya existe una cuenta con este correo electrónico.", 409, "email_taken");

            var businessType = Enum.TryParse<BusinessType>(request.BusinessType, true, out var bt) ? bt : BusinessType.Retail;
            var currency = string.IsNullOrWhiteSpace(request.Currency) ? "COP" : request.Currency.Trim().ToUpperInvariant();
            var symbol = string.IsNullOrWhiteSpace(request.CurrencySymbol) ? "$" : request.CurrencySymbol.Trim();

            var slug = SlugHelper.Create(businessName);
            var baseSlug = slug;
            var suffix = 1;
            while (await db.Tenants.AnyAsync(t => t.Slug == slug)) slug = $"{baseSlug}-{++suffix}";

            var tenant = new Tenant
            {
                Name = businessName,
                Slug = slug,
                Email = emailAddress,
                Phone = request.Phone,
                Country = request.Country ?? "Colombia",
                Currency = currency,
                CurrencySymbol = symbol,
                BusinessType = businessType,
                Plan = Plan.Starter,
                TrialEndsAt = DateTime.UtcNow.AddDays(14),
                TaxName = "IVA",
                TaxRate = 0,
                BusinessHours = "Lunes a viernes: 9:00 a.m. – 6:00 p.m.",
                PaymentMethods = "Efectivo, tarjetas y transferencia.",
                Description = $"Bienvenido a {businessName}."
            };
            db.Tenants.Add(tenant);

            var branch = new Branch
            {
                TenantId = tenant.Id,
                Name = "Sede Principal",
                Code = "MAIN",
                IsMain = true
            };
            db.Branches.Add(branch);

            var owner = new User
            {
                TenantId = tenant.Id,
                FullName = fullName,
                Email = emailAddress,
                PasswordHash = PasswordHasher.Hash(request.Password),
                Phone = request.Phone,
                Role = UserRole.Owner,
                BranchId = branch.Id,
                Permissions = string.Join(',', Permissions.All),
                SecurityStamp = Guid.NewGuid().ToString("N"),
                PasswordChangedAt = DateTime.UtcNow
            };
            db.Users.Add(owner);

            db.Categories.Add(new Category
            {
                TenantId = tenant.Id,
                Name = "General",
                Color = "#7C3AED",
                Description = "Categoría general de productos"
            });

            db.WhatsAppAccounts.Add(new WhatsAppAccount
            {
                TenantId = tenant.Id,
                IsEnabled = false,
                AiEnabled = true,
                BusinessHoursText = tenant.BusinessHours,
                PaymentMethodsText = tenant.PaymentMethods
            });

            db.AuditLogs.Add(new AuditLog
            {
                TenantId = tenant.Id,
                UserId = owner.Id,
                UserName = owner.FullName,
                Action = "auth.register",
                Entity = "Tenant",
                EntityId = tenant.Id.ToString(),
                Details = $"Negocio {tenant.Name} registrado",
                IpAddress = ClientIp(http)
            });

            await db.SaveChangesAsync();
            tenantContext.SetTenant(tenant.Id);
            await BusinessOperations.EnsureSubscriptionAsync(db, tenant.Id);

            await TrySendVerificationAsync(db, owner, email, emailOptions, config);

            var response = await IssueSessionAsync(owner, tenant, branch, tokens, sessions, cookies, http, false);
            return Results.Ok(response);
        }).AllowAnonymous();

        // ── Login ───────────────────────────────────────────────────────────
        group.MapPost("/login", async (LoginRequest request, AppDbContext db, JwtTokenService tokens,
            AuthSessionService sessions, AuthCookieService cookies, ITenantContext tenantContext,
            IConfiguration config, HttpContext http) =>
        {
            var emailAddress = NormalizeEmail(request.Email);
            var maxFailures = Math.Max(1, config.GetValue("Auth:MaxFailedAttempts", 5));
            var lockoutMinutes = Math.Max(1, config.GetValue("Auth:LockoutMinutes", 15));

            var user = await db.Users.IgnoreQueryFilters().Include(u => u.Tenant)
                .FirstOrDefaultAsync(u => u.Email == emailAddress);

            if (user is null)
            {
                PasswordHasher.Verify(request.Password ?? string.Empty, DummyHash.Value);
                throw InvalidCredentials();
            }

            if (user.LockoutEnd is not null && user.LockoutEnd > DateTime.UtcNow)
            {
                var minutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes));
                throw new ApiException($"Demasiados intentos fallidos. Intenta de nuevo en {minutes} minuto(s).",
                    429, "account_locked");
            }

            if (!PasswordHasher.Verify(request.Password ?? string.Empty, user.PasswordHash))
            {
                user.AccessFailedCount++;
                if (user.AccessFailedCount >= maxFailures)
                {
                    user.LockoutEnd = DateTime.UtcNow.AddMinutes(lockoutMinutes);
                    user.AccessFailedCount = 0;
                }
                await db.SaveChangesAsync();
                throw InvalidCredentials();
            }

            if (!user.IsActive) throw new ApiException("Tu usuario está desactivado. Contacta al administrador.", 403);
            if (user.Tenant is null || !user.Tenant.IsActive)
                throw new ApiException("El negocio está suspendido. Contacta con soporte.", 403);

            // Transparent hash upgrade when the algorithm cost changed.
            if (PasswordHasher.NeedsRehash(user.PasswordHash))
                user.PasswordHash = PasswordHasher.Hash(request.Password!);

            // Accounts created before security stamps existed get one on first login.
            if (string.IsNullOrEmpty(user.SecurityStamp))
                user.SecurityStamp = Guid.NewGuid().ToString("N");

            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            user.LastLoginAt = DateTime.UtcNow;
            tenantContext.SetTenant(user.TenantId);

            db.AuditLogs.Add(new AuditLog
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                UserName = user.FullName,
                Action = "auth.login",
                Entity = "User",
                EntityId = user.Id.ToString(),
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();

            var branch = user.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == user.BranchId);
            var response = await IssueSessionAsync(user, user.Tenant, branch, tokens, sessions, cookies, http, request.RememberMe);
            return Results.Ok(response);
        }).AllowAnonymous();

        // ── Public read-only demo ───────────────────────────────────────────
        // Anyone with the link can explore the demo business. The session is flagged
        // as demo in the JWT so DemoReadOnlyMiddleware blocks every write.
        group.MapPost("/demo", async (AppDbContext db, JwtTokenService tokens, AuthSessionService sessions,
            AuthCookieService cookies, ITenantContext tenantContext, HttpContext http) =>
        {
            var tenant = await db.Tenants.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Slug == DemoAccount.TenantSlug && t.IsActive);
            if (tenant is null)
                throw new ApiException("La demo no está disponible en este momento.", 404, "demo_unavailable");

            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.TenantId == tenant.Id && u.Email == DemoAccount.Email);
            if (user is null)
            {
                user = new User
                {
                    TenantId = tenant.Id,
                    FullName = "Visitante Demo",
                    Email = DemoAccount.Email,
                    PasswordHash = PasswordHasher.Hash(SecureToken.Create()),
                    Role = UserRole.Admin,
                    BranchId = null,
                    Permissions = string.Join(',', Permissions.All),
                    IsActive = true,
                    EmailVerifiedAt = DateTime.UtcNow
                };
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
            else if (!user.IsActive)
            {
                user.IsActive = true;
                await db.SaveChangesAsync();
            }

            tenantContext.SetTenant(tenant.Id);
            var response = await IssueSessionAsync(user, tenant, null, tokens, sessions, cookies, http, false);
            return Results.Ok(response);
        }).AllowAnonymous();

        // ── Refresh / logout ────────────────────────────────────────────────
        group.MapPost("/refresh", async (AppDbContext db, JwtTokenService tokens, AuthSessionService sessions,
            AuthCookieService cookies, ITenantContext tenantContext, HttpContext http) =>
        {
            if (!cookies.ValidateCsrf(http))
                throw new ApiException("La solicitud no pasó la validación de seguridad.", 403, "csrf_failed");

            var raw = cookies.ReadRefreshToken(http);
            if (string.IsNullOrWhiteSpace(raw)) throw new ApiException("Tu sesión expiró. Inicia sesión de nuevo.", 401, "no_session");

            var result = await sessions.RotateAsync(raw, ClientIp(http), UserAgent(http), false);
            if (result is null)
            {
                cookies.ClearSessionCookies(http);
                throw new ApiException("Tu sesión expiró. Inicia sesión de nuevo.", 401, "session_expired");
            }

            tenantContext.SetTenant(result.User.TenantId);
            var branch = result.User.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == result.User.BranchId);
            cookies.SetSessionCookies(http, result.RawToken, result.Token.ExpiresAt);

            var (access, expires) = tokens.Create(result.User, result.Tenant);
            return Results.Ok(new AuthResponse(access, expires, result.User.ToDto(branch?.Name), result.Tenant.ToDto(),
                branch?.ToDto(), result.User.PermissionList(), result.User.EmailVerifiedAt is not null,
                DemoAccount.IsDemo(result.User)));
        }).AllowAnonymous();

        group.MapPost("/logout", async (AuthSessionService sessions, AuthCookieService cookies, HttpContext http) =>
        {
            if (!cookies.ValidateCsrf(http))
                throw new ApiException("La solicitud no pasó la validación de seguridad.", 403, "csrf_failed");

            var raw = cookies.ReadRefreshToken(http);
            if (!string.IsNullOrWhiteSpace(raw)) await sessions.RevokeAsync(raw, "logout");
            cookies.ClearSessionCookies(http);
            return Results.Ok(new { message = "Sesión cerrada." });
        }).AllowAnonymous();

        group.MapPost("/logout-all", async (AuthSessionService sessions, AuthCookieService cookies,
            CurrentUser current, AppDbContext db, HttpContext http) =>
        {
            if (!cookies.ValidateCsrf(http))
                throw new ApiException("La solicitud no pasó la validación de seguridad.", 403, "csrf_failed");

            await sessions.RevokeAllAsync(current.Id, "logout_all");
            cookies.ClearSessionCookies(http);
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId,
                UserId = current.Id,
                UserName = current.Name,
                Action = "auth.logout_all",
                Entity = "User",
                EntityId = current.Id.ToString(),
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Cerramos todas tus sesiones." });
        }).RequireAuthorization();

        // ── Current user ────────────────────────────────────────────────────
        group.MapGet("/me", async (AppDbContext db, CurrentUser current) =>
        {
            var user = await db.Users.Include(u => u.Tenant).FirstOrDefaultAsync(u => u.Id == current.Id)
                ?? throw new ApiException("Usuario no encontrado.", 404);
            var tenant = user.Tenant ?? throw new ApiException("Negocio no encontrado.", 404);
            var branch = user.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == user.BranchId);

            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var usage = new UsageDto(
                await db.Users.CountAsync(),
                await db.Branches.CountAsync(),
                await db.Products.CountAsync(),
                await db.Customers.CountAsync(),
                await db.Sales.CountAsync(s => s.CreatedAt >= monthStart),
                await db.Messages.CountAsync(m => m.CreatedAt >= monthStart));
            return Results.Ok(new MeResponse(user.ToDto(branch?.Name), tenant.ToDto(), branch?.ToDto(),
                user.PermissionList(), BuildPlan(tenant), usage, DemoAccount.IsDemo(user)));
        }).RequireAuthorization();

        group.MapPut("/profile", async (UpdateProfileRequest request, AppDbContext db, CurrentUser current) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == current.Id) ?? throw new ApiException("Usuario no encontrado.", 404);
            user.FullName = Guard.Require(request.FullName, "El nombre es obligatorio.");
            user.Phone = request.Phone;
            user.AvatarUrl = request.AvatarUrl;
            await db.SaveChangesAsync();
            var branch = user.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == user.BranchId);
            return Results.Ok(user.ToDto(branch?.Name));
        }).RequireAuthorization();

        group.MapPost("/change-password", async (ChangePasswordRequest request, AppDbContext db, CurrentUser current,
            JwtTokenService tokens, AuthSessionService sessions, AuthCookieService cookies, IEmailSender email,
            HttpContext http) =>
        {
            ValidatePassword(request.NewPassword);
            var user = await db.Users.Include(u => u.Tenant).FirstOrDefaultAsync(u => u.Id == current.Id)
                ?? throw new ApiException("Usuario no encontrado.", 404);
            if (!PasswordHasher.Verify(request.CurrentPassword ?? string.Empty, user.PasswordHash))
                throw new ApiException("La contraseña actual no es correcta.", 400, "invalid_password");

            user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.PasswordChangedAt = DateTime.UtcNow;
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                UserName = user.FullName,
                Action = "auth.password_changed",
                Entity = "User",
                EntityId = user.Id.ToString(),
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();

            // Invalidate every existing refresh token; this device gets a fresh session below.
            await sessions.RevokeAllAsync(user.Id, "password_changed");
            if (user.Tenant is null) throw new ApiException("Negocio no encontrado.", 404);
            var branch = user.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == user.BranchId);
            var response = await IssueSessionAsync(user, user.Tenant, branch, tokens, sessions, cookies, http, false);

            await TrySend(() => email.SendAsync(EmailTemplates.PasswordChanged(user.Email, user.FullName)));
            return Results.Ok(response);
        }).RequireAuthorization();

        // ── Password recovery ───────────────────────────────────────────────
        group.MapPost("/forgot-password", async (ForgotPasswordRequest request, AppDbContext db,
            IEmailSender email, EmailOptions emailOptions, IConfiguration config, HttpContext http) =>
        {
            var emailAddress = NormalizeEmail(request.Email);
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Email == emailAddress && u.IsActive);

            if (user is not null)
            {
                var raw = SecureToken.Create();
                user.PasswordResetTokenHash = SecureToken.Hash(raw);
                user.PasswordResetExpiresAt = DateTime.UtcNow.AddMinutes(config.GetValue("Auth:PasswordResetMinutes", 30));
                db.AuditLogs.Add(new AuditLog
                {
                    TenantId = user.TenantId,
                    UserId = user.Id,
                    UserName = user.FullName,
                    Action = "auth.password_reset_requested",
                    Entity = "User",
                    EntityId = user.Id.ToString(),
                    IpAddress = ClientIp(http)
                });
                await db.SaveChangesAsync();

                var link = EmailTemplates.Link(emailOptions, "reset-password", raw);
                await TrySend(() => email.SendAsync(EmailTemplates.ResetPassword(user.Email, user.FullName, link)));
            }

            // Same response whether or not the account exists.
            return Results.Ok(new { message = "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña." });
        }).AllowAnonymous();

        group.MapPost("/reset-password", async (ResetPasswordRequest request, AppDbContext db, AuthSessionService sessions,
            AuthCookieService cookies, IEmailSender email, HttpContext http) =>
        {
            ValidatePassword(request.NewPassword);
            var hash = SecureToken.Hash(request.Token ?? string.Empty);
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.PasswordResetTokenHash == hash && u.PasswordResetExpiresAt > DateTime.UtcNow)
                ?? throw new ApiException("El enlace es inválido o ya expiró. Solicita uno nuevo.", 400, "invalid_token");

            user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
            user.PasswordResetTokenHash = null;
            user.PasswordResetExpiresAt = null;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.PasswordChangedAt = DateTime.UtcNow;
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                UserName = user.FullName,
                Action = "auth.password_reset",
                Entity = "User",
                EntityId = user.Id.ToString(),
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();

            await sessions.RevokeAllAsync(user.Id, "password_reset");
            cookies.ClearSessionCookies(http);
            await TrySend(() => email.SendAsync(EmailTemplates.PasswordChanged(user.Email, user.FullName)));
            return Results.Ok(new { message = "Tu contraseña fue actualizada. Ya puedes iniciar sesión." });
        }).AllowAnonymous();

        // ── Email verification ──────────────────────────────────────────────
        group.MapPost("/verify-email", async (VerifyEmailRequest request, AppDbContext db, CurrentUser current,
            HttpContext http) =>
        {
            var hash = SecureToken.Hash(request.Token ?? string.Empty);
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.EmailVerificationTokenHash == hash && u.EmailVerificationExpiresAt > DateTime.UtcNow)
                ?? throw new ApiException("El enlace de verificación es inválido o expiró.", 400, "invalid_token");

            user.EmailVerifiedAt = DateTime.UtcNow;
            user.EmailVerificationTokenHash = null;
            user.EmailVerificationExpiresAt = null;
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                UserName = user.FullName,
                Action = "auth.email_verified",
                Entity = "User",
                EntityId = user.Id.ToString(),
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "¡Correo verificado! Gracias por confirmar tu cuenta." });
        }).AllowAnonymous();

        group.MapPost("/resend-verification", async (ResendVerificationRequest request, AppDbContext db,
            CurrentUser current, IEmailSender email, EmailOptions emailOptions, IConfiguration config,
            HttpContext http) =>
        {
            var user = current.Id != Guid.Empty
                ? await db.Users.Include(u => u.Tenant).FirstOrDefaultAsync(u => u.Id == current.Id)
                : await db.Users.IgnoreQueryFilters().Include(u => u.Tenant)
                    .FirstOrDefaultAsync(u => u.Email == NormalizeEmail(request.Email));

            if (user is not null && user.EmailVerifiedAt is null)
            {
                await TrySendVerificationAsync(db, user, email, emailOptions, config);
                db.AuditLogs.Add(new AuditLog
                {
                    TenantId = user.TenantId,
                    UserId = user.Id,
                    UserName = user.FullName,
                    Action = "auth.verification_resent",
                    Entity = "User",
                    EntityId = user.Id.ToString(),
                    IpAddress = ClientIp(http)
                });
                await db.SaveChangesAsync();
            }

            return Results.Ok(new { message = "Si la cuenta necesita verificación, enviamos un nuevo correo." });
        }).AllowAnonymous();

        // ── Sessions ────────────────────────────────────────────────────────
        group.MapGet("/sessions", async (AppDbContext db, AuthSessionService sessions, AuthCookieService cookies,
            CurrentUser current, HttpContext http) =>
        {
            var tokens = await sessions.ActiveSessionsAsync(current.Id);

            Guid? currentSessionId = null;
            var raw = cookies.ReadRefreshToken(http);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var hash = SecureToken.Hash(raw);
                var match = await db.RefreshTokens.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TokenHash == hash);
                currentSessionId = match?.SessionId;
            }

            var list = tokens
                .Select(t => new SessionDto(t.SessionId, t.CreatedByIp, t.UserAgent, t.CreatedAt,
                    t.LastUsedAt, t.ExpiresAt, t.SessionId == currentSessionId))
                .ToList();
            return Results.Ok(list);
        }).RequireAuthorization();

        group.MapDelete("/sessions/{sessionId:guid}", async (Guid sessionId, AuthSessionService sessions,
            CurrentUser current) =>
        {
            var revoked = await sessions.RevokeSessionAsync(current.Id, sessionId);
            if (!revoked) throw new ApiException("Sesión no encontrada.", 404);
            return Results.Ok(new { message = "Sesión cerrada." });
        }).RequireAuthorization();

        // ── Invitations (public acceptance) ─────────────────────────────────
        group.MapGet("/invitations/preview", async (string token, AppDbContext db) =>
        {
            var hash = SecureToken.Hash(token ?? string.Empty);
            var invitation = await db.UserInvitations.IgnoreQueryFilters()
                .FirstOrDefaultAsync(i => i.TokenHash == hash)
                ?? throw new ApiException("La invitación no es válida.", 404, "invalid_invitation");
            if (invitation.AcceptedAt is not null)
                throw new ApiException("Esta invitación ya fue utilizada.", 409, "invitation_accepted");
            if (invitation.RevokedAt is not null)
                throw new ApiException("Esta invitación fue cancelada.", 409, "invitation_revoked");
            if (invitation.ExpiresAt <= DateTime.UtcNow)
                throw new ApiException("Esta invitación expiró. Pide una nueva.", 410, "invitation_expired");

            var tenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == invitation.TenantId)
                ?? throw new ApiException("Negocio no encontrado.", 404);
            var branchName = invitation.BranchId is null ? null
                : await db.Branches.IgnoreQueryFilters().Where(b => b.Id == invitation.BranchId).Select(b => b.Name).FirstOrDefaultAsync();

            return Results.Ok(new InvitationPreviewDto(invitation.Id, tenant.Name, invitation.Email,
                invitation.FullName, invitation.Role.ToString(), branchName, invitation.ExpiresAt));
        }).AllowAnonymous();

        group.MapPost("/invitations/accept", async (AcceptInvitationRequest request, AppDbContext db,
            JwtTokenService tokens, AuthSessionService sessions, AuthCookieService cookies,
            ITenantContext tenantContext, HttpContext http) =>
        {
            ValidatePassword(request.Password);
            var hash = SecureToken.Hash(request.Token ?? string.Empty);
            var invitation = await db.UserInvitations.IgnoreQueryFilters()
                .FirstOrDefaultAsync(i => i.TokenHash == hash)
                ?? throw new ApiException("La invitación no es válida.", 404, "invalid_invitation");
            if (invitation.AcceptedAt is not null)
                throw new ApiException("Esta invitación ya fue utilizada.", 409, "invitation_accepted");
            if (invitation.RevokedAt is not null)
                throw new ApiException("Esta invitación fue cancelada.", 409, "invitation_revoked");
            if (invitation.ExpiresAt <= DateTime.UtcNow)
                throw new ApiException("Esta invitación expiró. Pide una nueva.", 410, "invitation_expired");

            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == invitation.Email))
                throw new ApiException("Ya existe una cuenta con este correo.", 409, "email_taken");

            tenantContext.SetTenant(invitation.TenantId);
            var tenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == invitation.TenantId)
                ?? throw new ApiException("Negocio no encontrado.", 404);

            var permissions = invitation.PermissionList();
            if (permissions.Length == 0) permissions = Permissions.DefaultFor(invitation.Role);

            var user = new User
            {
                TenantId = invitation.TenantId,
                FullName = string.IsNullOrWhiteSpace(request.FullName) ? invitation.FullName : request.FullName.Trim(),
                Email = invitation.Email,
                PasswordHash = PasswordHasher.Hash(request.Password),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? invitation.Phone : request.Phone.Trim(),
                Role = invitation.Role,
                BranchId = invitation.BranchId,
                Permissions = string.Join(',', permissions),
                EmailVerifiedAt = DateTime.UtcNow, // accepting an emailed invitation proves inbox ownership
                SecurityStamp = Guid.NewGuid().ToString("N"),
                PasswordChangedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            invitation.AcceptedAt = DateTime.UtcNow;

            db.AuditLogs.Add(new AuditLog
            {
                TenantId = invitation.TenantId,
                UserId = user.Id,
                UserName = user.FullName,
                Action = "auth.invitation_accepted",
                Entity = "User",
                EntityId = user.Id.ToString(),
                Details = $"Invitación aceptada como {invitation.Role}",
                IpAddress = ClientIp(http)
            });
            await db.SaveChangesAsync();

            var branch = invitation.BranchId is null ? null
                : await db.Branches.FirstOrDefaultAsync(b => b.Id == invitation.BranchId);
            var response = await IssueSessionAsync(user, tenant, branch, tokens, sessions, cookies, http, false);
            return Results.Ok(response);
        }).AllowAnonymous();
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static async Task<AuthResponse> IssueSessionAsync(User user, Tenant tenant, Branch? branch,
        JwtTokenService tokens, AuthSessionService sessions, AuthCookieService cookies, HttpContext http,
        bool rememberMe)
    {
        var (rawToken, refreshToken) = await sessions.CreateAsync(user, ClientIp(http), UserAgent(http), rememberMe);
        cookies.SetSessionCookies(http, rawToken, refreshToken.ExpiresAt);
        var (access, expires) = tokens.Create(user, tenant);
        return new AuthResponse(access, expires, user.ToDto(branch?.Name), tenant.ToDto(), branch?.ToDto(),
            user.PermissionList(), user.EmailVerifiedAt is not null, DemoAccount.IsDemo(user));
    }

    private static async Task TrySendVerificationAsync(AppDbContext db, User user, IEmailSender email,
        EmailOptions emailOptions, IConfiguration config)
    {
        if (user.EmailVerifiedAt is not null) return;
        var raw = SecureToken.Create();
        user.EmailVerificationTokenHash = SecureToken.Hash(raw);
        user.EmailVerificationExpiresAt = DateTime.UtcNow.AddHours(config.GetValue("Auth:EmailVerificationHours", 48));
        await db.SaveChangesAsync();

        var link = EmailTemplates.Link(emailOptions, "verify-email", raw);
        await TrySend(() => email.SendAsync(EmailTemplates.VerifyEmail(user.Email, user.FullName, link)));
    }

    private static async Task TrySend(Func<Task> send)
    {
        try { await send(); }
        catch { /* Email failures must not break the primary action. */ }
    }

    private static ApiException InvalidCredentials() =>
        new("Correo o contraseña incorrectos.", 401, "invalid_credentials");

    private static string NormalizeEmail(string? value)
    {
        var email = Guard.Require(value, "El correo electrónico es obligatorio.").ToLowerInvariant();
        if (!email.Contains('@') || !email.Contains('.'))
            throw new ApiException("Ingresa un correo electrónico válido.", 400, "invalid_email");
        return email;
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new ApiException("La contraseña debe tener al menos 8 caracteres.", 400, "weak_password");
        if (password.Length > 128)
            throw new ApiException("La contraseña no puede superar 128 caracteres.", 400, "weak_password");
    }

    private static string? ClientIp(HttpContext? http) =>
        http?.Connection.RemoteIpAddress?.ToString();

    private static string? UserAgent(HttpContext? http) =>
        http?.Request.Headers.UserAgent.ToString() is { Length: > 0 } value
            ? (value.Length <= 400 ? value : value[..400])
            : null;

    public static PlanInfoDto BuildPlan(Tenant tenant)
    {
        var limits = PlanLimits.For(tenant.Plan);
        return new(limits.Name, limits.Users, limits.Branches, limits.Products, tenant.TrialEndsAt);
    }
}
