using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexComerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DemoCopPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One-time conversion of the seeded "Empire Store" demo from USD-like sample
            // amounts to realistic Colombian pesos. Runs only when the demo tenant is
            // still marked as USD, so it is safe on fresh databases (already COP) and
            // never touches real customer tenants.
            migrationBuilder.Sql("""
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Demo data is not reverted to sample USD amounts.
        }
    }
}
