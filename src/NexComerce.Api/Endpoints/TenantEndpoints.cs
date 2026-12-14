using Microsoft.EntityFrameworkCore;
using NexComerce.Api.Contracts;
using NexComerce.Api.Infrastructure;
using NexComerce.Domain.Audit;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;

namespace NexComerce.Api.Endpoints;

public static class TenantEndpoints
{
    public static void MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var tenant = app.MapGroup("/api/tenant").WithTags("Negocio").RequireAuthorization();
        tenant.MapGet("", async (AppDbContext db, CurrentUser current) =>
        {
            var t = await db.Tenants.FirstOrDefaultAsync(x => x.Id == current.TenantId) ?? throw new ApiException("Negocio no encontrado.", 404);
            return Results.Ok(t.ToDto());
        });

        tenant.MapPut("", async (UpdateTenantRequest request, AppDbContext db, CurrentUser current) =>
        {
            var t = await db.Tenants.FirstOrDefaultAsync(x => x.Id == current.TenantId) ?? throw new ApiException("Negocio no encontrado.", 404);
            t.Name = Guard.Require(request.Name, "El nombre del negocio es obligatorio.");
            t.Phone = request.Phone;
            t.Address = request.Address;
            t.City = request.City;
            t.Country = request.Country;
            t.Currency = string.IsNullOrWhiteSpace(request.Currency) ? t.Currency : request.Currency.ToUpperInvariant();
            t.CurrencySymbol = string.IsNullOrWhiteSpace(request.CurrencySymbol) ? t.CurrencySymbol : request.CurrencySymbol;
            t.Locale = request.Locale ?? t.Locale;
            t.TimeZone = request.TimeZone ?? t.TimeZone;
            if (Enum.TryParse<BusinessType>(request.BusinessType, true, out var bt)) t.BusinessType = bt;
            t.LogoUrl = request.LogoUrl;
            t.Description = request.Description;
            t.TaxName = request.TaxName;
            t.TaxRate = Math.Clamp(request.TaxRate, 0, 100);
            t.TaxIncluded = request.TaxIncluded;
            t.BusinessHours = request.BusinessHours;
            t.PaymentMethods = request.PaymentMethods;
            t.Website = request.Website;
            t.Instagram = request.Instagram;
            await db.SaveChangesAsync();
            return Results.Ok(t.ToDto());
        }).RequirePermission(Permissions.SettingsManage);

        app.MapGet("/api/plans", () => Results.Ok(new[]
        {
            new { id = "Starter", name = "Starter", price = 0, users = 5, branches = 2, products = 500, features = new[] { "POS y ventas", "Inventario básico", "WhatsApp con IA", "Reportes esenciales" } },
            new { id = "Growth", name = "Growth", price = 39900, users = 15, branches = 5, products = 5000, features = new[] { "Todo Starter", "Multi-sucursal", "Automatizaciones WhatsApp", "Reportes avanzados" } },
            new { id = "Business", name = "Business", price = 89900, users = 100, branches = 25, products = 100000, features = new[] { "Todo Growth", "IA personalizada", "Roles avanzados", "Soporte prioritario" } }
        })).RequireAuthorization();
    }
}

public static class TeamEndpoints
{
    private static readonly (string Key, string Label, string Group)[] PermissionCatalog =
    [
        (Permissions.DashboardView, "Ver dashboard", "General"),
        (Permissions.ProductsManage, "Gestionar productos", "Catálogo"),
        (Permissions.InventoryManage, "Gestionar inventario", "Catálogo"),
        (Permissions.SalesManage, "Registrar y anular ventas", "Ventas"),
        (Permissions.CustomersManage, "Gestionar clientes y cartera", "Contactos"),
        (Permissions.SuppliersManage, "Gestionar proveedores", "Contactos"),
        (Permissions.ExpensesManage, "Gestionar gastos", "Finanzas"),
        (Permissions.ReportsView, "Ver reportes", "Reportes"),
        (Permissions.EmployeesManage, "Gestionar empleados", "Administración"),
        (Permissions.SettingsManage, "Configurar el negocio", "Administración"),
        (Permissions.WhatsAppManage, "Gestionar WhatsApp", "WhatsApp")
    ];

    public static void MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/team").WithTags("Equipo").RequireAuthorization();

        // ── Active members ──────────────────────────────────────────────────
        group.MapGet("/users", async (AppDbContext db) =>
        {
            var users = await db.Users.AsNoTracking()
                .Where(u => u.Email != DemoAccount.Email)
                .OrderBy(u => u.FullName).ToListAsync();
            var branchIds = users.Where(u => u.BranchId != null).Select(u => u.BranchId!.Value).Distinct().ToList();
            var branches = await db.Branches.Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Name);
            return Results.Ok(users.Select(u => u.ToDto(
                u.BranchId != null && branches.TryGetValue(u.BranchId.Value, out var bn) ? bn : null)).ToList());
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapPut("/users/{id:guid}", async (Guid id, UpdateUserRequest request, AppDbContext db,
            CurrentUser current, AuthSessionService sessions) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id) ?? throw new ApiException("Usuario no encontrado.", 404);
            if (user.Role == UserRole.Owner && current.Role != UserRole.Owner) Guard.Forbidden("No puedes modificar al propietario.");
            if (current.IsScoped())
            {
                if (user.BranchId != current.BranchId) Guard.NotFound("Usuario no encontrado.");
                if (user.Role is UserRole.Owner or UserRole.Admin) Guard.Forbidden("No puedes modificar a un administrador.");
            }
            if (!Enum.TryParse<UserRole>(request.Role, true, out var role)) role = user.Role;
            if (role == UserRole.Owner && current.Role != UserRole.Owner) Guard.Forbidden("Solo el propietario puede asignar ese rol.");
            if (current.IsScoped() && (role is UserRole.Owner or UserRole.Admin))
                Guard.Forbidden("No puedes asignar ese rol.");
            if (id == current.Id && !request.IsActive) Guard.BadRequest("No puedes desactivar tu propio usuario.");
            var targetBranch = current.IsScoped() ? current.Resolve(request.BranchId) : request.BranchId;
            if (targetBranch.HasValue && !await db.Branches.AnyAsync(b => b.Id == targetBranch))
                Guard.BadRequest("La sucursal indicada no existe.");

            user.FullName = Guard.Require(request.FullName, "El nombre es obligatorio.");
            user.Phone = request.Phone;
            user.Role = role;
            user.BranchId = targetBranch;
            user.IsActive = request.IsActive;
            if (request.Permissions is not null)
            {
                var permissions = request.Permissions.Where(p => Permissions.All.Contains(p));
                if (current.IsScoped()) permissions = permissions.Where(p => current.HasPermission(p));
                user.Permissions = string.Join(',', permissions);
            }

            if (!request.IsActive)
            {
                user.SecurityStamp = Guid.NewGuid().ToString("N");
                await sessions.RevokeAllAsync(user.Id, "user_deactivated");
            }

            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId, UserId = current.Id, UserName = current.Name,
                Action = "user.updated", Entity = "User", EntityId = user.Id.ToString(),
                Details = $"Empleado {user.FullName} ({role}) activo={request.IsActive}"
            });
            await db.SaveChangesAsync();

            var branch = user.BranchId == null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == user.BranchId);
            return Results.Ok(user.ToDto(branch?.Name));
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapDelete("/users/{id:guid}", async (Guid id, AppDbContext db, CurrentUser current,
            AuthSessionService sessions) =>
        {
            if (id == current.Id) Guard.BadRequest("No puedes desactivar tu propio usuario.");
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id) ?? throw new ApiException("Usuario no encontrado.", 404);
            if (user.Role == UserRole.Owner) Guard.BadRequest("No puedes desactivar al propietario del negocio.");
            user.IsActive = false;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId, UserId = current.Id, UserName = current.Name,
                Action = "user.deactivated", Entity = "User", EntityId = user.Id.ToString(),
                Details = $"Empleado {user.FullName} desactivado"
            });
            await db.SaveChangesAsync();
            await sessions.RevokeAllAsync(user.Id, "user_deactivated");
            return Results.Ok(new { message = "Usuario desactivado." });
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapGet("/roles", () => Results.Ok(new[]
        {
            new { id = "Owner", name = "Propietario", description = "Acceso total al negocio y la facturación.", permissions = Permissions.All },
            new { id = "Admin", name = "Administrador", description = "Acceso completo a la operación.", permissions = Permissions.All },
            new { id = "Manager", name = "Gerente", description = "Operación, inventario, ventas, gastos y WhatsApp.", permissions = Permissions.DefaultFor(UserRole.Manager) },
            new { id = "Cashier", name = "Cajero", description = "Ventas y clientes.", permissions = Permissions.DefaultFor(UserRole.Cashier) },
            new { id = "Warehouse", name = "Bodega", description = "Productos e inventario.", permissions = Permissions.DefaultFor(UserRole.Warehouse) },
            new { id = "Support", name = "Asesor", description = "Clientes y conversaciones de WhatsApp.", permissions = Permissions.DefaultFor(UserRole.Support) }
        })).RequirePermission(Permissions.EmployeesManage);

        group.MapGet("/permissions", () => Results.Ok(PermissionCatalog.Select(p => new { p.Key, p.Label, p.Group, assigned = false })))
            .RequirePermission(Permissions.EmployeesManage);

        // ── Invitations ─────────────────────────────────────────────────────
        group.MapGet("/invitations", async (AppDbContext db) =>
        {
            var invitations = await db.UserInvitations.AsNoTracking()
                .OrderByDescending(i => i.CreatedAt).ToListAsync();
            var branchIds = invitations.Where(i => i.BranchId != null).Select(i => i.BranchId!.Value).Distinct().ToList();
            var branches = await db.Branches.Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Name);
            return Results.Ok(invitations.Select(i => i.ToDto(
                i.BranchId != null && branches.TryGetValue(i.BranchId.Value, out var bn) ? bn : null)).ToList());
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapPost("/invitations", async (CreateInvitationRequest request, AppDbContext db, CurrentUser current,
            IEmailSender email, EmailOptions emailOptions, IConfiguration config) =>
        {
            var tenant = await db.Tenants.FirstAsync(t => t.Id == current.TenantId);
            await PlanEntitlements.EnsureCanInviteUserAsync(db, tenant);

            var emailAddress = Guard.Require(request.Email, "El correo es obligatorio.").ToLowerInvariant();
            if (!emailAddress.Contains('@') || !emailAddress.Contains('.'))
                Guard.BadRequest("Ingresa un correo electrónico válido.");
            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == emailAddress))
                throw new ApiException("Ya existe una cuenta con este correo.", 409, "email_taken");
            if (await db.UserInvitations.AnyAsync(i => i.Email == emailAddress && i.AcceptedAt == null &&
                    i.RevokedAt == null && i.ExpiresAt > DateTime.UtcNow))
                throw new ApiException("Ya hay una invitación pendiente para este correo.", 409, "invitation_pending");

            if (!Enum.TryParse<UserRole>(request.Role, true, out var role)) role = UserRole.Cashier;
            if (role == UserRole.Owner && current.Role != UserRole.Owner)
                Guard.Forbidden("Solo el propietario puede invitar a otro propietario.");
            if (current.IsScoped() && (role is UserRole.Owner or UserRole.Admin))
                Guard.Forbidden("No puedes invitar usuarios con ese rol.");
            var invitationBranch = current.IsScoped() ? current.Resolve(request.BranchId) : request.BranchId;
            if (invitationBranch.HasValue && !await db.Branches.AnyAsync(b => b.Id == invitationBranch))
                Guard.BadRequest("La sucursal indicada no existe.");

            var permissions = request.Permissions is not null
                ? request.Permissions.Where(p => Permissions.All.Contains(p)).ToArray()
                : Permissions.DefaultFor(role);
            if (current.IsScoped())
                permissions = permissions.Where(p => current.HasPermission(p)).ToArray();

            var raw = SecureToken.Create();
            var invitation = new UserInvitation
            {
                TenantId = current.TenantId,
                Email = emailAddress,
                FullName = Guard.Require(request.FullName, "El nombre es obligatorio."),
                Role = role,
                BranchId = invitationBranch,
                Phone = request.Phone,
                Permissions = string.Join(',', permissions),
                TokenHash = SecureToken.Hash(raw),
                ExpiresAt = DateTime.UtcNow.AddDays(config.GetValue("Auth:InvitationDays", 7)),
                InvitedByUserId = current.Id,
                InvitedByName = current.Name,
                LastSentAt = DateTime.UtcNow
            };
            db.UserInvitations.Add(invitation);
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId, UserId = current.Id, UserName = current.Name,
                Action = "invitation.created", Entity = "UserInvitation", EntityId = invitation.Id.ToString(),
                Details = $"Invitación para {invitation.Email} ({role})"
            });
            await db.SaveChangesAsync();

            var link = EmailTemplates.Link(emailOptions, "invite", raw);
            await TrySend(() => email.SendAsync(EmailTemplates.Invitation(invitation.Email, invitation.FullName,
                tenant.Name, role.ToString(), link)));

            var branch = invitation.BranchId is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == invitation.BranchId);
            return Results.Created($"/api/team/invitations/{invitation.Id}", invitation.ToDto(branch?.Name));
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapPost("/invitations/{id:guid}/resend", async (Guid id, AppDbContext db, CurrentUser current,
            IEmailSender email, EmailOptions emailOptions, IConfiguration config) =>
        {
            var invitation = await db.UserInvitations.FirstOrDefaultAsync(i => i.Id == id)
                ?? throw new ApiException("Invitación no encontrada.", 404);
            if (invitation.AcceptedAt is not null) Guard.BadRequest("Esta invitación ya fue aceptada.");
            if (invitation.RevokedAt is not null) Guard.BadRequest("Esta invitación fue cancelada.");

            var tenant = await db.Tenants.FirstAsync(t => t.Id == current.TenantId);
            var raw = SecureToken.Create();
            invitation.TokenHash = SecureToken.Hash(raw);
            invitation.ExpiresAt = DateTime.UtcNow.AddDays(config.GetValue("Auth:InvitationDays", 7));
            invitation.LastSentAt = DateTime.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId, UserId = current.Id, UserName = current.Name,
                Action = "invitation.resent", Entity = "UserInvitation", EntityId = invitation.Id.ToString(),
                Details = $"Reenvío a {invitation.Email}"
            });
            await db.SaveChangesAsync();

            var link = EmailTemplates.Link(emailOptions, "invite", raw);
            await TrySend(() => email.SendAsync(EmailTemplates.Invitation(invitation.Email, invitation.FullName,
                tenant.Name, invitation.Role.ToString(), link)));
            return Results.Ok(new { message = "Invitación reenviada." });
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapDelete("/invitations/{id:guid}", async (Guid id, AppDbContext db, CurrentUser current) =>
        {
            var invitation = await db.UserInvitations.FirstOrDefaultAsync(i => i.Id == id)
                ?? throw new ApiException("Invitación no encontrada.", 404);
            if (invitation.AcceptedAt is not null) Guard.BadRequest("Esta invitación ya fue aceptada.");
            invitation.RevokedAt = DateTime.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = current.TenantId, UserId = current.Id, UserName = current.Name,
                Action = "invitation.revoked", Entity = "UserInvitation", EntityId = invitation.Id.ToString(),
                Details = $"Invitación cancelada para {invitation.Email}"
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Invitación cancelada." });
        }).RequirePermission(Permissions.EmployeesManage);

        // ── Branches ────────────────────────────────────────────────────────
        group.MapGet("/branches", async (AppDbContext db, CurrentUser current) =>
        {
            var query = db.Branches.AsNoTracking().AsQueryable();
            if (current.IsScoped()) query = query.Where(b => b.Id == current.BranchId);
            var branches = await query.OrderByDescending(b => b.IsMain).ThenBy(b => b.Name).ToListAsync();
            var counts = await db.Users.GroupBy(u => u.BranchId).Select(g => new { BranchId = g.Key, Count = g.Count() }).ToListAsync();
            return Results.Ok(branches.Select(b => b.ToDto(counts.FirstOrDefault(c => c.BranchId == b.Id)?.Count ?? 0)).ToList());
        });

        group.MapPost("/branches", async (SaveBranchRequest request, AppDbContext db, CurrentUser current) =>
        {
            if (current.IsScoped()) Guard.Forbidden("Solo un administrador puede crear sedes.");
            var tenant = await db.Tenants.FirstAsync(t => t.Id == current.TenantId);
            await PlanEntitlements.EnsureCanAddBranchAsync(db, tenant);
            var name = Guard.Require(request.Name, "El nombre de la sucursal es obligatorio.");
            var code = Guard.Require(request.Code, "El código de la sucursal es obligatorio.").ToUpperInvariant();
            if (await db.Branches.AnyAsync(b => b.Code == code)) Guard.BadRequest($"El código {code} ya está en uso.");
            var branch = new Branch
            {
                Name = name, Code = code, Address = request.Address, City = request.City,
                Phone = request.Phone, IsMain = false, IsActive = request.IsActive
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            return Results.Created($"/api/team/branches/{branch.Id}", branch.ToDto());
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapPut("/branches/{id:guid}", async (Guid id, SaveBranchRequest request, AppDbContext db, CurrentUser current) =>
        {
            if (current.IsScoped()) Guard.Forbidden("Solo un administrador puede modificar sedes.");
            var branch = await db.Branches.FirstOrDefaultAsync(b => b.Id == id) ?? throw new ApiException("Sucursal no encontrada.", 404);
            var code = Guard.Require(request.Code, "El código de la sucursal es obligatorio.").ToUpperInvariant();
            if (await db.Branches.AnyAsync(b => b.Id != id && b.Code == code)) Guard.BadRequest($"El código {code} ya está en uso.");
            branch.Name = Guard.Require(request.Name, "El nombre de la sucursal es obligatorio.");
            branch.Code = code;
            branch.Address = request.Address;
            branch.City = request.City;
            branch.Phone = request.Phone;
            branch.IsActive = request.IsActive;
            if (request.IsMain && !branch.IsMain)
            {
                var currentMain = await db.Branches.FirstOrDefaultAsync(b => b.IsMain && b.Id != id);
                if (currentMain is not null) currentMain.IsMain = false;
                branch.IsMain = true;
            }
            await db.SaveChangesAsync();
            var count = await db.Users.CountAsync(u => u.BranchId == id);
            return Results.Ok(branch.ToDto(count));
        }).RequirePermission(Permissions.EmployeesManage);

        group.MapDelete("/branches/{id:guid}", async (Guid id, AppDbContext db, CurrentUser current) =>
        {
            if (current.IsScoped()) Guard.Forbidden("Solo un administrador puede desactivar sedes.");
            var branch = await db.Branches.FirstOrDefaultAsync(b => b.Id == id) ?? throw new ApiException("Sucursal no encontrada.", 404);
            if (branch.IsMain) Guard.BadRequest("No puedes desactivar la sede principal.");
            branch.IsActive = false;
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Sucursal desactivada." });
        }).RequirePermission(Permissions.EmployeesManage);
    }

    private static async Task TrySend(Func<Task> send)
    {
        try { await send(); }
        catch { /* Email failures must not roll back the invitation. */ }
    }
}
