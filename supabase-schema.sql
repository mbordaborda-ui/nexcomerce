CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "AuditLogs" (
        "Id" uuid NOT NULL,
        "UserId" uuid,
        "UserName" text,
        "Action" text NOT NULL,
        "Entity" text NOT NULL,
        "EntityId" text,
        "Details" text,
        "IpAddress" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_AuditLogs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Categories" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "Color" text NOT NULL,
        "Icon" text,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Categories" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Customers" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "DocumentNumber" text,
        "Email" text,
        "Phone" text,
        "Address" text,
        "Notes" text,
        "Tags" text,
        "LoyaltyPoints" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Customers" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Expenses" (
        "Id" uuid NOT NULL,
        "Category" text NOT NULL,
        "Description" text NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Date" timestamp with time zone NOT NULL,
        "PaymentMethod" integer NOT NULL,
        "SupplierId" uuid,
        "BranchId" uuid,
        "UserId" uuid,
        "Notes" text,
        "ReceiptUrl" text,
        "IsRecurring" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Expenses" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "InventoryMovements" (
        "Id" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "VariantId" uuid,
        "BranchId" uuid,
        "Type" integer NOT NULL,
        "Quantity" integer NOT NULL,
        "PreviousStock" integer NOT NULL,
        "NewStock" integer NOT NULL,
        "Reference" text,
        "Notes" text,
        "UserId" uuid,
        "ProductName" text,
        "UserName" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_InventoryMovements" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Sales" (
        "Id" uuid NOT NULL,
        "Number" text NOT NULL,
        "BranchId" uuid,
        "CustomerId" uuid,
        "CustomerName" text,
        "UserId" uuid,
        "UserName" text,
        "Subtotal" numeric(18,2) NOT NULL,
        "Discount" numeric(18,2) NOT NULL,
        "Tax" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "PaidAmount" numeric(18,2) NOT NULL,
        "Change" numeric(18,2) NOT NULL,
        "PaymentMethod" integer NOT NULL,
        "Status" integer NOT NULL,
        "Notes" text,
        "Channel" text,
        "CancelledAt" timestamp with time zone,
        "CancelReason" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Sales" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Suppliers" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "ContactName" text,
        "DocumentNumber" text,
        "Email" text,
        "Phone" text,
        "Address" text,
        "Notes" text,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Suppliers" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Tenants" (
        "Id" uuid NOT NULL,
        "Name" character varying(160) NOT NULL,
        "Slug" text NOT NULL,
        "Email" text NOT NULL,
        "Phone" text,
        "Address" text,
        "City" text,
        "Country" text,
        "Currency" text NOT NULL,
        "CurrencySymbol" text NOT NULL,
        "Locale" text NOT NULL,
        "TimeZone" text NOT NULL,
        "BusinessType" integer NOT NULL,
        "LogoUrl" text,
        "Description" text,
        "TaxName" text,
        "TaxRate" numeric(5,2) NOT NULL,
        "TaxIncluded" boolean NOT NULL,
        "BusinessHours" text,
        "PaymentMethods" text,
        "Website" text,
        "Instagram" text,
        "Plan" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "TrialEndsAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        CONSTRAINT "PK_Tenants" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "WhatsAppAccounts" (
        "Id" uuid NOT NULL,
        "WabaId" text,
        "PhoneNumberId" text,
        "DisplayPhoneNumber" text,
        "AccessToken" text,
        "VerifyToken" text NOT NULL,
        "AppSecret" text,
        "IsEnabled" boolean NOT NULL,
        "AiEnabled" boolean NOT NULL,
        "AiModel" text,
        "WelcomeMessage" text NOT NULL,
        "FallbackMessage" text NOT NULL,
        "HandoffMessage" text NOT NULL,
        "BusinessHoursText" text,
        "LocationText" text,
        "PaymentMethodsText" text,
        "ServicesText" text,
        "SystemPrompt" text,
        "AutoReplyEnabled" boolean NOT NULL,
        "ProductLookupEnabled" boolean NOT NULL,
        "ConnectedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_WhatsAppAccounts" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "WhatsAppContacts" (
        "Id" uuid NOT NULL,
        "WaId" text NOT NULL,
        "Name" text,
        "Phone" text,
        "CustomerId" uuid,
        "LastMessageAt" timestamp with time zone NOT NULL,
        "UnreadCount" integer NOT NULL,
        "IsBlocked" boolean NOT NULL,
        "AvatarUrl" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_WhatsAppContacts" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "WhatsAppFaqs" (
        "Id" uuid NOT NULL,
        "Question" text NOT NULL,
        "Answer" text NOT NULL,
        "Keywords" text,
        "Priority" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_WhatsAppFaqs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Products" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "Sku" text NOT NULL,
        "Barcode" text,
        "Description" text,
        "CategoryId" uuid,
        "Type" integer NOT NULL,
        "Price" numeric(18,2) NOT NULL,
        "Cost" numeric(18,2) NOT NULL,
        "CompareAtPrice" numeric(18,2),
        "Unit" text NOT NULL,
        "ImageUrl" text,
        "Brand" text,
        "IsActive" boolean NOT NULL,
        "TrackStock" boolean NOT NULL,
        "Stock" integer NOT NULL,
        "MinStock" integer NOT NULL,
        "Tags" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Products" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Products_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "SaleItems" (
        "Id" uuid NOT NULL,
        "SaleId" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "VariantId" uuid,
        "ProductName" text NOT NULL,
        "VariantName" text,
        "Sku" text,
        "Quantity" integer NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "UnitCost" numeric(18,2) NOT NULL,
        "Discount" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_SaleItems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SaleItems_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Branches" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "Code" text NOT NULL,
        "Address" text,
        "City" text,
        "Phone" text,
        "IsMain" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Branches" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Branches_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Conversations" (
        "Id" uuid NOT NULL,
        "ContactId" uuid NOT NULL,
        "AssignedUserId" uuid,
        "AssignedUserName" text,
        "Status" integer NOT NULL,
        "LastMessagePreview" text,
        "LastMessageAt" timestamp with time zone NOT NULL,
        "MessageCount" integer NOT NULL,
        "Tags" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Conversations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Conversations_WhatsAppContacts_ContactId" FOREIGN KEY ("ContactId") REFERENCES "WhatsAppContacts" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "ProductVariants" (
        "Id" uuid NOT NULL,
        "ProductId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Sku" text,
        "Price" numeric(18,2),
        "Stock" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_ProductVariants" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ProductVariants_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Users" (
        "Id" uuid NOT NULL,
        "FullName" text NOT NULL,
        "Email" character varying(200) NOT NULL,
        "PasswordHash" text NOT NULL,
        "Phone" text,
        "AvatarUrl" text,
        "Role" integer NOT NULL,
        "BranchId" uuid,
        "Permissions" text NOT NULL,
        "IsActive" boolean NOT NULL,
        "LastLoginAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Users" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Users_Branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES "Branches" ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_Users_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE TABLE "Messages" (
        "Id" uuid NOT NULL,
        "ConversationId" uuid NOT NULL,
        "Direction" integer NOT NULL,
        "Body" text NOT NULL,
        "Type" text,
        "MediaUrl" text,
        "Status" text,
        "IsAutomated" boolean NOT NULL,
        "Intent" text,
        "SentByUserId" uuid,
        "SentByName" text,
        "ExternalId" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Messages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Messages_Conversations_ConversationId" FOREIGN KEY ("ConversationId") REFERENCES "Conversations" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Branches_TenantId_Code" ON "Branches" ("TenantId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Categories_TenantId_Name" ON "Categories" ("TenantId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Conversations_ContactId" ON "Conversations" ("ContactId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Conversations_TenantId_LastMessageAt" ON "Conversations" ("TenantId", "LastMessageAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_InventoryMovements_TenantId_CreatedAt" ON "InventoryMovements" ("TenantId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Messages_ConversationId" ON "Messages" ("ConversationId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Messages_TenantId_CreatedAt" ON "Messages" ("TenantId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Products_CategoryId" ON "Products" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Products_TenantId_Sku" ON "Products" ("TenantId", "Sku");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_ProductVariants_ProductId" ON "ProductVariants" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_SaleItems_SaleId" ON "SaleItems" ("SaleId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Sales_TenantId_Number" ON "Sales" ("TenantId", "Number");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Tenants_Slug" ON "Tenants" ("Slug");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Users_BranchId" ON "Users" ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_Users_TenantId" ON "Users" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE INDEX "IX_WhatsAppAccounts_TenantId_PhoneNumberId" ON "WhatsAppAccounts" ("TenantId", "PhoneNumberId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_WhatsAppContacts_TenantId_WaId" ON "WhatsAppContacts" ("TenantId", "WaId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261117143847_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261117143847_InitialCreate', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "CashSessions" (
        "Id" uuid NOT NULL,
        "BranchId" uuid,
        "BranchName" text,
        "UserId" uuid,
        "UserName" text,
        "OpenedAt" timestamp with time zone NOT NULL,
        "ClosedAt" timestamp with time zone,
        "OpeningAmount" numeric(18,2) NOT NULL,
        "SalesAmount" numeric(18,2) NOT NULL,
        "IncomeAmount" numeric(18,2) NOT NULL,
        "ExpenseAmount" numeric(18,2) NOT NULL,
        "ExpectedAmount" numeric(18,2) NOT NULL,
        "CountedAmount" numeric(18,2),
        "Difference" numeric(18,2) NOT NULL,
        "Status" integer NOT NULL,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_CashSessions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "Orders" (
        "Id" uuid NOT NULL,
        "Number" text NOT NULL,
        "Channel" integer NOT NULL,
        "Status" integer NOT NULL,
        "CustomerId" uuid,
        "CustomerName" text NOT NULL,
        "CustomerPhone" text,
        "BranchId" uuid,
        "Total" numeric(18,2) NOT NULL,
        "DueAt" timestamp with time zone,
        "DeliveredAt" timestamp with time zone,
        "SaleId" uuid,
        "SaleNumber" text,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Orders" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "Receivables" (
        "Id" uuid NOT NULL,
        "CustomerId" uuid,
        "CustomerName" text NOT NULL,
        "CustomerPhone" text,
        "SaleId" uuid,
        "SaleNumber" text,
        "Concept" text NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "PaidAmount" numeric(18,2) NOT NULL,
        "IssuedAt" timestamp with time zone NOT NULL,
        "DueDate" timestamp with time zone NOT NULL,
        "PaidAt" timestamp with time zone,
        "Status" integer NOT NULL,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Receivables" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "Subscriptions" (
        "Id" uuid NOT NULL,
        "Plan" integer NOT NULL,
        "Cycle" integer NOT NULL,
        "Status" integer NOT NULL,
        "CurrentPeriodStart" timestamp with time zone NOT NULL,
        "CurrentPeriodEnd" timestamp with time zone NOT NULL,
        "TrialEndsAt" timestamp with time zone,
        "CancelledAt" timestamp with time zone,
        "LastPaymentAt" timestamp with time zone,
        "BasePrice" numeric(18,2) NOT NULL,
        "AddonsPrice" numeric(18,2) NOT NULL,
        "Discount" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "Addons" text,
        "PaymentMethod" text,
        "PaymentChannel" text,
        "LastInvoiceNumber" text,
        "CancelAtPeriodEnd" boolean NOT NULL,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_Subscriptions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "CashMovements" (
        "Id" uuid NOT NULL,
        "CashSessionId" uuid NOT NULL,
        "Type" integer NOT NULL,
        "Concept" text NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "PaymentMethod" text,
        "Reference" text,
        "SaleId" uuid,
        "UserId" uuid,
        "UserName" text,
        "Date" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_CashMovements" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CashMovements_CashSessions_CashSessionId" FOREIGN KEY ("CashSessionId") REFERENCES "CashSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "OrderItems" (
        "Id" uuid NOT NULL,
        "OrderId" uuid NOT NULL,
        "ProductId" uuid,
        "ProductName" text NOT NULL,
        "Quantity" integer NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_OrderItems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_OrderItems_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "ReceivablePayments" (
        "Id" uuid NOT NULL,
        "ReceivableId" uuid NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Date" timestamp with time zone NOT NULL,
        "Method" text,
        "Reference" text,
        "Notes" text,
        "UserId" uuid,
        "UserName" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_ReceivablePayments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ReceivablePayments_Receivables_ReceivableId" FOREIGN KEY ("ReceivableId") REFERENCES "Receivables" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE TABLE "SubscriptionInvoices" (
        "Id" uuid NOT NULL,
        "Number" text NOT NULL,
        "Plan" text NOT NULL,
        "Cycle" integer NOT NULL,
        "Subtotal" numeric(18,2) NOT NULL,
        "Addons" numeric(18,2) NOT NULL,
        "Discount" numeric(18,2) NOT NULL,
        "Tax" numeric(18,2) NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "Status" integer NOT NULL,
        "IssuedAt" timestamp with time zone NOT NULL,
        "DueAt" timestamp with time zone NOT NULL,
        "PaidAt" timestamp with time zone,
        "PaymentMethod" text,
        "PaymentChannel" text,
        "Reference" text,
        "CouponCode" text,
        "Description" text,
        "AddonList" text,
        "SubscriptionId" uuid,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_SubscriptionInvoices" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SubscriptionInvoices_Subscriptions_SubscriptionId" FOREIGN KEY ("SubscriptionId") REFERENCES "Subscriptions" ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_CashMovements_CashSessionId" ON "CashMovements" ("CashSessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_CashMovements_TenantId_Date" ON "CashMovements" ("TenantId", "Date");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_CashSessions_TenantId_Status" ON "CashSessions" ("TenantId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_OrderItems_OrderId" ON "OrderItems" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE UNIQUE INDEX "IX_Orders_TenantId_Number" ON "Orders" ("TenantId", "Number");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_Orders_TenantId_Status" ON "Orders" ("TenantId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_ReceivablePayments_ReceivableId" ON "ReceivablePayments" ("ReceivableId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_Receivables_TenantId_DueDate" ON "Receivables" ("TenantId", "DueDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE INDEX "IX_SubscriptionInvoices_SubscriptionId" ON "SubscriptionInvoices" ("SubscriptionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE UNIQUE INDEX "IX_SubscriptionInvoices_TenantId_Number" ON "SubscriptionInvoices" ("TenantId", "Number");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    CREATE UNIQUE INDEX "IX_Subscriptions_TenantId" ON "Subscriptions" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261120181414_OperationsAndBilling') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261120181414_OperationsAndBilling', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "AccessFailedCount" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "EmailVerificationExpiresAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "EmailVerificationTokenHash" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "EmailVerifiedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "LockoutEnd" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "PasswordChangedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "PasswordResetExpiresAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "PasswordResetTokenHash" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    ALTER TABLE "Users" ADD "SecurityStamp" character varying(64) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    UPDATE "Users" SET "SecurityStamp" = replace(gen_random_uuid()::text, '-', '') WHERE "SecurityStamp" = '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE TABLE "RefreshTokens" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "SessionId" uuid NOT NULL,
        "TokenHash" character varying(64) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        "ReplacedByTokenHash" text,
        "CreatedByIp" text,
        "UserAgent" text,
        "LastUsedAt" timestamp with time zone NOT NULL,
        "RevokeReason" text,
        "Persistent" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_RefreshTokens" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_RefreshTokens_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE TABLE "UserInvitations" (
        "Id" uuid NOT NULL,
        "Email" character varying(200) NOT NULL,
        "FullName" character varying(160) NOT NULL,
        "Role" integer NOT NULL,
        "BranchId" uuid,
        "Phone" text,
        "Permissions" text NOT NULL,
        "TokenHash" character varying(64) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "AcceptedAt" timestamp with time zone,
        "RevokedAt" timestamp with time zone,
        "LastSentAt" timestamp with time zone,
        "InvitedByUserId" uuid NOT NULL,
        "InvitedByName" text NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_UserInvitations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_UserInvitations_Branches_BranchId" FOREIGN KEY ("BranchId") REFERENCES "Branches" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_Users_EmailVerificationTokenHash" ON "Users" ("EmailVerificationTokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_Users_PasswordResetTokenHash" ON "Users" ("PasswordResetTokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_RefreshTokens_ExpiresAt" ON "RefreshTokens" ("ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_RefreshTokens_TenantId_UserId_SessionId" ON "RefreshTokens" ("TenantId", "UserId", "SessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE UNIQUE INDEX "IX_RefreshTokens_TokenHash" ON "RefreshTokens" ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_RefreshTokens_UserId" ON "RefreshTokens" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_UserInvitations_BranchId" ON "UserInvitations" ("BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE INDEX "IX_UserInvitations_TenantId_Email" ON "UserInvitations" ("TenantId", "Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    CREATE UNIQUE INDEX "IX_UserInvitations_TokenHash" ON "UserInvitations" ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211154129_AuthSecurity') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261211154129_AuthSecurity', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppContacts" ADD "LastInboundAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppContacts" ADD "OptOutReason" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppContacts" ADD "OptedOutAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiApiKey" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiBaseUrl" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiFallbackToHuman" boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiLanguage" text DEFAULT 'es';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiMaxTokens" integer NOT NULL DEFAULT 350;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiProvider" text DEFAULT 'openai';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiTemperature" numeric NOT NULL DEFAULT 0.3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AiTone" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "AutomatedRepliesPerHour" integer NOT NULL DEFAULT 25;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "HandoffKeywords" text NOT NULL DEFAULT 'asesor,humano,persona real,agente,vendedor,hablar con alguien,atencion al cliente';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "OptOutKeywords" text NOT NULL DEFAULT 'baja,stop,no molestar,cancelar,no escribir,no gracias';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "OptOutMessage" text NOT NULL DEFAULT 'Listo, no enviaremos más mensajes automáticos. Si necesitas algo, escríbenos y con gusto te ayudamos. 💜';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "Respect24HourWindow" boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "Messages" ADD "FailureReason" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    ALTER TABLE "Messages" ADD "StatusUpdatedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214153529_WhatsAppAiAssistant') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214153529_WhatsAppAiAssistant', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214154153_BranchScoping') THEN
    ALTER TABLE "Receivables" ADD "BranchId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214154153_BranchScoping') THEN
    CREATE INDEX "IX_Receivables_TenantId_BranchId" ON "Receivables" ("TenantId", "BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214154153_BranchScoping') THEN
    UPDATE "Receivables" r
    SET "BranchId" = b."Id"
    FROM (
        SELECT DISTINCT ON ("TenantId") "TenantId", "Id"
        FROM "Branches"
        ORDER BY "TenantId", "IsMain" DESC, "CreatedAt"
    ) b
    WHERE r."TenantId" = b."TenantId" AND r."BranchId" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214154153_BranchScoping') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214154153_BranchScoping', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuEnabled" boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuPdfCaption" text DEFAULT 'Este es nuestro menú 📋 ¿Qué te gustaría pedir?';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuPdfContent" bytea;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuPdfFileName" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuPdfToken" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "MenuPdfUrl" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    ALTER TABLE "WhatsAppAccounts" ADD "SendMenuPdf" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    CREATE TABLE "MenuCategories" (
        "Id" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "Position" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_MenuCategories" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    CREATE TABLE "MenuItems" (
        "Id" uuid NOT NULL,
        "CategoryId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "Price" numeric(18,2) NOT NULL,
        "IsAvailable" boolean NOT NULL,
        "Position" integer NOT NULL,
        "Tags" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone,
        "TenantId" uuid NOT NULL,
        CONSTRAINT "PK_MenuItems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_MenuItems_MenuCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "MenuCategories" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    CREATE INDEX "IX_MenuCategories_TenantId_Position" ON "MenuCategories" ("TenantId", "Position");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    CREATE INDEX "IX_MenuItems_CategoryId" ON "MenuItems" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    CREATE INDEX "IX_MenuItems_TenantId_CategoryId" ON "MenuItems" ("TenantId", "CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214163203_WhatsAppMenu') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214163203_WhatsAppMenu', '10.0.15');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214214636_DemoCopPrices') THEN
    DO $$
    DECLARE
        demo_id uuid;
    BEGIN
        SELECT "Id" INTO demo_id
        FROM "Tenants"
        WHERE "Slug" = 'empire-store' AND "Currency" = 'USD';

        IF demo_id IS NULL THEN
            RETURN;
        END IF;

        UPDATE "Tenants"
        SET "Currency" = 'COP', "CurrencySymbol" = '$', "Locale" = 'es-CO'
        WHERE "Id" = demo_id;

        -- Product prices and costs (COP)
        UPDATE "Products" p
        SET "Price" = v.price, "Cost" = v.cost
        FROM (VALUES
            ('ROP-001', 79900::numeric, 34000::numeric),
            ('ROP-002', 159900::numeric, 68000::numeric),
            ('ROP-003', 189900::numeric, 82000::numeric),
            ('ROP-004', 259900::numeric, 116000::numeric),
            ('ROP-005', 109900::numeric, 44000::numeric),
            ('TEC-001', 179900::numeric, 84000::numeric),
            ('TEC-002', 299900::numeric, 142000::numeric),
            ('TEC-003', 139900::numeric, 60000::numeric),
            ('TEC-004', 99900::numeric, 38000::numeric),
            ('TEC-005', 69900::numeric, 24000::numeric),
            ('BEL-001', 56900::numeric, 18000::numeric),
            ('BEL-002', 37900::numeric, 10000::numeric),
            ('BEL-003', 64000::numeric, 22000::numeric),
            ('BEL-004', 156000::numeric, 58000::numeric),
            ('CAL-001', 179000::numeric, 76000::numeric),
            ('CAL-002', 239000::numeric, 104000::numeric),
            ('ACC-001', 90000::numeric, 28000::numeric),
            ('ACC-002', 84000::numeric, 30000::numeric),
            ('ACC-003', 270000::numeric, 122000::numeric),
            ('ACC-004', 49900::numeric, 16000::numeric),
            ('SRV-001', 120000::numeric, 40000::numeric),
            ('SRV-002', 30000::numeric, 8000::numeric)
        ) AS v(sku, price, cost)
        WHERE p."TenantId" = demo_id AND p."Sku" = v.sku;

        UPDATE "ProductVariants" pv
        SET "Price" = p."Price"
        FROM "Products" p
        WHERE pv."ProductId" = p."Id" AND p."TenantId" = demo_id;

        -- Expenses (COP)
        UPDATE "Expenses" e
        SET "Amount" = v.amount
        FROM (VALUES
            ('Arriendo local sede principal', 4800000::numeric),
            ('Pago de nómina quincenal', 7600000::numeric),
            ('Pauta en redes sociales', 900000::numeric),
            ('Energía y agua', 560000::numeric),
            ('Envíos y mensajería', 640000::numeric),
            ('Empaques y bolsas', 360000::numeric),
            ('Herramientas y suscripciones', 190000::numeric),
            ('Influencer colaboración', 1200000::numeric),
            ('Mantenimiento de vitrinas', 280000::numeric),
            ('Arriendo bodega', 1800000::numeric)
        ) AS v(description, amount)
        WHERE e."TenantId" = demo_id AND e."Description" = v.description;

        -- Cash sessions and movements (COP)
        UPDATE "CashSessions"
        SET "OpeningAmount" = 150000, "SalesAmount" = 2840000, "IncomeAmount" = 120000,
            "ExpenseAmount" = 190000, "ExpectedAmount" = 3070000, "CountedAmount" = 3040000,
            "Difference" = -30000,
            "Notes" = 'Cierre con faltante de $30.000. Se revisó con el equipo.'
        WHERE "TenantId" = demo_id AND "Notes" LIKE 'Cierre con faltante de $15%';

        UPDATE "CashSessions"
        SET "OpeningAmount" = 200000, "IncomeAmount" = 40000, "ExpenseAmount" = 25000,
            "ExpectedAmount" = 215000
        WHERE "TenantId" = demo_id AND "Notes" = 'Turno de la mañana.';

        UPDATE "CashMovements" m
        SET "Amount" = v.new_amount
        FROM (VALUES
            ('Apertura de caja', 150::numeric, 150000::numeric),
            ('Apertura de caja', 200::numeric, 200000::numeric),
            ('Ventas en efectivo del día', 1420::numeric, 2840000::numeric),
            ('Cobro de cuenta pendiente', 60::numeric, 120000::numeric),
            ('Domicilio y mensajería', 95::numeric, 190000::numeric),
            ('Abono de cliente', 40::numeric, 40000::numeric),
            ('Compra de insumos de aseo', 25::numeric, 25000::numeric)
        ) AS v(concept, old_amount, new_amount)
        WHERE m."TenantId" = demo_id AND m."Concept" = v.concept AND m."Amount" = v.old_amount;

        -- Receivables (COP)
        UPDATE "Receivables"
        SET "BranchId" = (SELECT "Id" FROM "Branches" WHERE "TenantId" = demo_id AND "IsMain" LIMIT 1)
        WHERE "TenantId" = demo_id AND "BranchId" IS NULL;

        UPDATE "Receivables" r
        SET "Total" = v.total, "PaidAmount" = v.paid
        FROM (VALUES
            ('Venta a crédito V-2604-0091', 640000::numeric, 240000::numeric),
            ('Venta a crédito V-2604-0104', 1080000::numeric, 0::numeric),
            ('Venta a crédito V-2603-0078', 360000::numeric, 0::numeric),
            ('Venta a crédito V-2604-0119', 1520000::numeric, 600000::numeric),
            ('Venta a crédito V-2604-0126', 190000::numeric, 0::numeric),
            ('Venta a crédito V-2603-0082', 520000::numeric, 520000::numeric)
        ) AS v(concept, total, paid)
        WHERE r."TenantId" = demo_id AND r."Concept" = v.concept;

        UPDATE "ReceivablePayments" p
        SET "Amount" = r."PaidAmount"
        FROM "Receivables" r
        WHERE p."ReceivableId" = r."Id" AND r."TenantId" = demo_id AND r."PaidAmount" > 0;

        -- Historical sales and orders follow the new product prices
        UPDATE "SaleItems" si
        SET "UnitPrice" = p."Price", "UnitCost" = p."Cost", "Total" = p."Price" * si."Quantity"
        FROM "Products" p
        WHERE si."ProductId" = p."Id" AND si."TenantId" = demo_id AND p."TenantId" = demo_id;

        WITH per_sale AS (
            SELECT si."SaleId", SUM(si."Total") AS subtotal
            FROM "SaleItems" si
            WHERE si."TenantId" = demo_id
            GROUP BY si."SaleId"
        ), calc AS (
            SELECT ps."SaleId", ps.subtotal,
                   CASE WHEN s."Discount" > 0 THEN ROUND(ps.subtotal * 0.10, 2) ELSE 0 END AS discount
            FROM per_sale ps
            JOIN "Sales" s ON s."Id" = ps."SaleId"
            WHERE s."TenantId" = demo_id
        )
        UPDATE "Sales" s
        SET "Subtotal" = c.subtotal,
            "Discount" = c.discount,
            "Tax" = ROUND((c.subtotal - c.discount) * 0.19, 2),
            "Total" = ROUND((c.subtotal - c.discount) * 1.19, 2),
            "PaidAmount" = CASE WHEN s."PaymentMethod" = 0
                THEN CEIL(ROUND((c.subtotal - c.discount) * 1.19, 2) / 10) * 10
                ELSE ROUND((c.subtotal - c.discount) * 1.19, 2) END,
            "Change" = CASE WHEN s."PaymentMethod" = 0
                THEN CEIL(ROUND((c.subtotal - c.discount) * 1.19, 2) / 10) * 10 - ROUND((c.subtotal - c.discount) * 1.19, 2)
                ELSE 0 END
        FROM calc c
        WHERE s."Id" = c."SaleId";

        UPDATE "OrderItems" oi
        SET "UnitPrice" = p."Price", "Total" = p."Price" * oi."Quantity"
        FROM "Products" p
        WHERE oi."ProductId" = p."Id" AND oi."TenantId" = demo_id AND p."TenantId" = demo_id;

        UPDATE "Orders" o
        SET "Total" = t.total
        FROM (
            SELECT "OrderId", SUM("Total") AS total
            FROM "OrderItems"
            WHERE "TenantId" = demo_id
            GROUP BY "OrderId"
        ) t
        WHERE o."Id" = t."OrderId" AND o."TenantId" = demo_id;

        -- FAQ and inbox messages mention COP amounts now
        UPDATE "WhatsAppFaqs"
        SET "Answer" = REPLACE("Answer", 'superiores a $80.', 'superiores a $150.000.')
        WHERE "TenantId" = demo_id AND "Answer" LIKE '%superiores a $80.%';

        UPDATE "Messages"
        SET "Body" = REPLACE(REPLACE(REPLACE(REPLACE("Body",
                '$39.90', '$79.900'),
                '$149.00', '$299.900'),
                'superiores a $80.', 'superiores a $150.000.'),
                '$89.90', '$179.900')
        WHERE "TenantId" = demo_id
          AND ("Body" LIKE '%$39.90%' OR "Body" LIKE '%$149.00%'
               OR "Body" LIKE '%superiores a $80.%' OR "Body" LIKE '%$89.90%');
    END $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214214636_DemoCopPrices') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214214636_DemoCopPrices', '10.0.15');
    END IF;
END $EF$;
COMMIT;

