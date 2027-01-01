# KiryanaPOS Business Rules

**Status of this document:** these are the normative rules for the business workflow layer. The current milestone implements the schema, constraints, integer math/calculators and posting services for products/opening stock (including package units, effective-dated price history, product/category/payment-method translations, images, barcodes and batch/expiry tracking with FEFO), categories/brands/store settings, parties and payments, sales and held bills (including permission-checked unit-price override, minimum-sale enforcement, device linkage and optional backdated posting inside an existing open fiscal period), sale returns and full sale reversal, purchases and purchase returns (including negotiated credits), inventory adjustments/counts, inter-branch transfers including partial receipt and draft/in-transit cancellation, batch/expiry propagation, cash sessions, expenses (including backdating and automated Owner in-app alerts) and reversals, reports (including stock/slow-moving/expiry, customer/supplier statements and detailed end-of-day), automated low-stock Owner alerts, finance account/fiscal-period administration, scheduled/encrypted verified backup/restore with matching product-image media archive, durable receipt templates/print jobs, device registration, localized-resource overrides and bundled Urdu/Sindhi fonts, plus the Avalonia desktop screens. The client demonstration uses the approved single-PC policy defaults recorded in `DECISIONS.md`. Remaining deferred scope is explicitly marked below (cloud sync, physical print transport, hardware acceptance and some production accounting sign-offs). Where a rule depends on a product/tax/accounting choice that is still open for production, it is marked **[OPEN]** and repeated in `DECISIONS.md`.

## 1. Core principles

1. All money is integer paisa (`long`); all quantities are integer milli-units (1/1000, `long`); weighted-average cost is micro-paisa per one base unit (`long`). No floating point or `decimal` is persisted or used for money.
2. Rounding is half away from zero, applied only at explicit calculation boundaries using `MoneyMath`/`QuantityMath`/`WeightedAverageCost`. Intermediate totals are computed in `Int128` where necessary. Remainders are allocated deterministically; round each line, then allocate invoice-level rounding differences to the largest line(s) by value, then line number, so document totals equal the sum of posted lines.
3. Every stock change creates exactly one immutable `StockMovement` and updates the branch/product `StockBalances` row in the same transaction. Stock never goes negative.
4. Every monetary posting creates one balanced `JournalEntry` with at least one debit and one credit. Posted journals, movements, cash transactions and party ledger rows are never updated or deleted; mistakes are corrected with linked reversals.
5. Inventory value, COGS, revenue, tax, receivables, payables, tenders and cash all post in the **same** immediate transaction as the document header/lines and number allocation.
6. Posted business documents are immutable. A draft stock adjustment/count/transfer may be edited while draft; once posted it may only be reversed. Sales, purchases, returns, payments, expenses and journals have no draft workflow: they post atomically.
7. Soft deletion applies to masters only. A soft-deleted or inactive master cannot be used on a new document. Existing history retains its FK and snapshots.
8. Audit user ids and timestamps are filled by the server from the authenticated user and UTC clock; clients cannot supply audit fields or `RowVersion`.

## 2. Units, quantities and prices

- Each `Product` has one canonical `BaseUnitId`; stock balances, movements, COGS and weighted-average cost are always in that base unit.
- A `ProductUnit` defines `1 selected unit = ConversionNumerator / ConversionDenominator base units`. Base quantity = `QuantityMath.ToBaseQuantityMilli(QuantityMilli, numerator, denominator)`. Exactly one product unit is the base unit and its factor must be 1/1 (application validation). At most one default sale unit and one default purchase unit exist per product (filtered unique indexes).
- A line stores the selected unit quantity, the factor snapshot, and the converted base quantity. Returns and reprints use those snapshots, never today's product configuration.
- Unit price and cost are per selected unit, in paisa. `Gross = MoneyMath.LineAmount(QuantityMilli, UnitPricePaisa)` (quantity x price / 1000). `Net = Gross - LineDiscount`. Line discount must be between 0 and Gross.
- Tax rate comes from `Product.TaxRateBasisPoints` at the time of sale/purchase (0 to 10000 bp = 0% to 100%) and is snapshotted on the line. `Tax = MoneyMath.TaxAmount(Net, TaxRateBasisPoints)` (net x bp / 10000). Line total = Net + Tax.
- Price selection uses `ProductPrices`: the active row for the product unit and price type whose effective interval contains the document time. Sales resolve `Retail` and `MinimumSale` as of the requested `saleDateUtc` (or current UTC when omitted); posting a backdated sale before a product's price `EffectiveFromUtc` can yield no applicable price. `Wholesale`, `MinimumSale` and `PurchaseReference` are maintained as effective-dated values, with saving a new row closing the prior active same-type row using `EffectiveToUtc`/`IsActive` while preserving historical amounts. A sale unit price below the active `MinimumSale` requires `sales.price.override` (otherwise rejected with `minimum_price_override_required`); the approved demo policy treats `Wholesale` as reference-only and keeps promotions/price rules out of scope. **[OPEN production sign-off]** minimum-sale/wholesale policy and override reason capture beyond the approved demo default.
- **Approved demo tax default:** tax-exclusive retail pricing using current configured product rates, with tax computed from discounted net amounts and added to line total (`LineTotal = Net + Tax`). **[OPEN production sign-off]** whether Pakistani retail prices must be tax-inclusive (if so extract tax from entered price while storing `Net`, `Tax`, and `LineTotal` consistently); confirm with the store's tax adviser.
- **Approved demo tax scope:** per-product basis points using current configured rates; store-level default rates, exempt goods, further tax, advance tax on purchases and withholding are not modeled as separate rules yet. **[OPEN production sign-off]** tax scope and rates.

## 3. Weighted-average perpetual inventory

For branch `B` and product `P`, `StockBalances` holds `QuantityMilli`, `AverageCostMicroPaisa` and `ReorderLevelMilli`.

### 3.1 Receipts (increase stock)

`WeightedAverageCost.ApplyReceipt(existingQty, existingAvg, receivedQty, receivedTotalCostPaisa)`:

- If `receivedQty <= 0` or `receivedTotalCostPaisa < 0`, reject.
- New average = `round((existingQty * existingAvg + receivedTotalCostPaisa * 1_000_000_000) / (existingQty + receivedQty))` (micro-paisa per base unit).
- A zero-cost receipt is allowed (free samples) and dilutes the weighted average.
- If existing quantity is zero, the existing average must be zero and the new average is simply the receipt's actual cost per base unit.
- Each receipt `StockMovement` records `MovementType`, `QuantityInMilli = baseQty`, `QuantityOutMilli = 0`, `UnitCostMicroPaisa` = actual cost per base unit of this movement, `TotalCostPaisa` = actual total cost, and `BalanceAfterMilli`.
- `StockMovement.UnitCostMicroPaisa` is the movement's own cost basis. For a receipt it is the actual cost; for an issue it is the current weighted-average cost at issue time. `StockBalances.AverageCostMicroPaisa` is always the blended average after all movements.

### 3.2 Issues (decrease stock)

- Before any issue, verify `StockBalances.QuantityMilli >= baseQty`; otherwise reject the whole transaction (no negative stock, including at the line level).
- `Value = MoneyMath.RoundDivide(baseQty * currentAverageMicro, 1_000_000_000)` paisa.
- `AverageAfterIssue(currentQty, currentAvg, baseQty)`: average stays unchanged for a partial issue; when the issue brings quantity to exactly zero, average resets to zero.
- Each issue movement has `QuantityInMilli = 0`, `QuantityOutMilli = baseQty`, `UnitCostMicroPaisa = current average before issue`, `TotalCostPaisa = Value`, and `BalanceAfterMilli = quantity after issue`.

### 3.3 Movement types and cost source

| Event | Movement type | Direction | Cost used |
|---|---|---|---|
| Opening stock adjustment | `Opening` | In | Actual cost entered on the adjustment line |
| Purchase (goods received) | `Purchase` | In | Actual purchase carrying cost (including non-recoverable tax and allocated invoice discounts) |
| Sale | `Sale` | Out | Current branch/product weighted-average cost |
| Sale return, restocked | `SaleReturn` | In | Original `SaleItem.UnitCostMicroPaisa` |
| Sale return, not restocked | none | - | No stock or inventory value change; cost stays in COGS |
| Purchase return | `PurchaseReturn` | Out | Current weighted-average cost at return time |
| Adjustment increase / opening | `AdjustmentIncrease` / `Opening` | In | Cost entered on adjustment line |
| Adjustment decrease / damage / expiry | `AdjustmentDecrease`, `Damage`, `Expiry` | Out | Current weighted-average cost at posting (damage/expiry use current average) |
| Stock count gain | `StockCountGain` | In | Current weighted-average cost at posting |
| Stock count loss | `StockCountLoss` | Out | Current weighted-average cost at posting |
| Transfer dispatch | `TransferOut` | Out | Source branch current weighted-average cost |
| Transfer receipt | `TransferIn` | In | Carrying unit cost from `StockTransferItem` (`UnitCostMicroPaisa`) |

Sale returns restock at the original sale cost, which is blended into the current average using `ApplyReceipt`. Purchase returns remove stock at current average; the difference between that value and the supplier credit is a purchase price variance (section 8). Stock transfer receipts blend the transferred unit cost into the destination average.

### 3.4 Batch tracking

- **Implementation status:** batch/expiry tracking and FEFO allocation are **implemented** across opening stock, purchases, purchase returns/reversals, sales, sale returns, adjustments, physical counts and inter-branch transfers. See ADR-039.
- `ProductBatches` rows are scoped by branch/product/batch number (case-insensitive) and track received and remaining quantities alongside batch-linked `StockMovements`. Product-level `StockBalances` and weighted-average valuation remain the accounting projection.
- Expiry-tracked products must be batch-tracked. Receipts require a batch number and, when expiry-tracked, an expiry date; manufacturing/expiry metadata conflicts are rejected. Outbound flows consume active positive batches in FEFO order (earliest expiry first, no-expiry last, oldest receipt, id tie-break) or the explicitly selected batch after branch/product/remaining validation. Batch quantities never go negative; sale returns restore the exact sold batch allocations and purchase-return reversals restore the returned batch. Transfers keep batch identity from source dispatch to destination receipt.

## 4. Parties, credit and advances

- Customer balance sign: **positive = customer owes store (receivable/Udhar)**; negative = customer has store credit/advance.
- Supplier balance sign: **positive = store owes supplier (payable)**; negative = supplier has credit/advance with the store (or store has paid ahead).
- `Customer.CreditLimitPaisa` and `Supplier.CreditLimitPaisa` are limits (0 means no credit allowed). Before posting a credit sale, projected customer balance must be <= credit limit; before posting a credit purchase, projected supplier payable must be <= credit limit; implemented services reject overruns with `credit_limit_exceeded`. Limits are currently checked store-wide (balances are store-wide in the schema while ledger rows carry a branch id); per-branch checking remains **[OPEN]**.
- Credit sale (`CreditPaisa > 0`) requires an identified customer (`Customers` FK and check constraint). Credit purchase always has a supplier.
- Applying a customer advance (`AdvanceAppliedPaisa > 0`) requires an identified customer and uses only that customer's available negative balance; it may not exceed `GrandTotal - PaidTotal`. Available advance = `max(0, -Customer.BalancePaisa before posting)`.
- Applying a supplier credit (`AdvanceAppliedPaisa > 0`) uses only that supplier's available negative balance and may not exceed `GrandTotal - PaidTotal`.
- For sales and purchases with identified parties, the subledger posts the **full document amount** on the full-credit entry type and posts a separate opposite entry only for external `Payments`. Advance application has **no separate payment row and no separate ledger row**; it is reflected by the resulting running balance. Example: customer advance 1,000, invoice gross 1,500, external receipt 200, credit 300: ledger debit `CreditSale` 1,500 and credit `PaymentReceived` 200; prior balance -1,000 becomes 300 (= credit). Available advance used = 1,000.
- Customer ledger entries: `CreditSale` debit, `PaymentReceived` credit, `SalesReturn` credit, `RefundPaid` debit, `OpeningBalance` debit or credit, `Adjustment` either direction, `Reversal` opposite of the reversed entry. Only one of debit/credit is positive.
- Supplier ledger entries: `CreditPurchase` credit, `PaymentMade` debit, `PurchaseReturn` debit, `RefundReceived` credit, `OpeningBalance` either, `Adjustment` either, `Reversal` opposite. Only one of debit/credit is positive.
- Running balances: every ledger insert computes stored `BalanceAfterPaisa` from the party's current `BalancePaisa` plus the new debit (customer) or credit (supplier), or minus credit (customer) / debit (supplier); the party's `BalancePaisa` and `RowVersion` are updated in the same immediate transaction. Customer and supplier statements order rows by `(EntryDateUtc, Id)` and recompute displayed running balances chronologically from the statement opening balance, so an out-of-order/backdated posting inside the open period still produces correct statement balances. **Approved demo backdating policy:** sales and expenses may carry an optional UTC timestamp that is not in the future and whose store-local business date is covered by an existing open fiscal period; missing periods are not auto-created (`period_not_open`). Corrections/reversals remain in the current open period. Reversing or editing posted history is never allowed; production backdated-entry policy beyond the current open period remains an owner/accountant sign-off item.
- Walk-in sales have no `CustomerId`: `CreditPaisa` and `AdvanceAppliedPaisa` must be zero, so the invoice must be fully tendered externally. Walk-in returns have no `CustomerId`: `CreditPaisa` must be zero, so the whole return is refunded externally.

## 5. Sales

### 5.1 Posting validation

- Cart must have at least one line; each line has positive quantity, non-negative price/discount, tax rate 0..10000, and sufficient branch stock for the converted base quantity (checked cumulatively across lines of the same product).
- `SubtotalPaisa = sum(GrossAmountPaisa)`. `LineDiscountTotalPaisa = sum(LineDiscountPaisa)`. Line discounts cannot exceed line gross.
- `InvoiceDiscountPaisa` must be between 0 and `Subtotal - LineDiscountTotal`. The invoice discount is allocated across lines pro rata to line `NetAmount` (before invoice discount) using `DiscountAllocator` largest-remainder allocation (ties by larger line weight, then line order), so line net revenue after all discounts sums exactly to `Subtotal - LineDiscountTotal - InvoiceDiscount`. (`SaleItems` stores line-level values and the allocated invoice-discount share/net revenue.)
- Tax is computed per line on the discounted net amount as described in section 2 using `SaleCalculator`: `TaxTotalPaisa = sum(TaxPaisa)`; `GrandTotalPaisa = Subtotal - LineDiscountTotal - InvoiceDiscount + TaxTotal = sum(LineTotal) - InvoiceDiscount`. Implemented default: tax-exclusive retail prices, tax computed per line before invoice discount and not recomputed after it; **[OPEN]** whether invoice discount should reduce taxable base.
- Settlement: `GrandTotal = PaidTotal + AdvanceApplied + Credit`. `PaidTotal` is the sum of posted external `Payments` applied to this sale (only those with `Purpose = SaleReceipt` and `Direction = MoneyIn`); `AdvanceApplied` consumes customer credit; `Credit` increases customer receivable. A customer sale with no external tender is valid when credit/advance covers the full total; a walk-in sale with unpaid remainder is rejected with `credit_requires_customer`. Desktop POS accepts blank/zero tender rows (ignores zero amounts) and supports payment-less customer sales.
- Payment rows must each have positive `AmountPaisa`; cash rows may carry `TenderedAmountPaisa >= AmountPaisa`. Change = cash tendered minus cash applied, only for cash-drawer methods, and equals `Sale.ChangePaisa`; non-cash tenders cannot overpay. Total cash change cannot exceed cash tendered for the sale. Change changes drawer movement, not revenue.
- Every cash-drawer tender requires an open `CashSession` for the cashier's register and branch; non-cash tenders do not require a session but still post to their payment-method account.
- Document number is allocated as `Sale` with the branch's sequence inside the transaction. `SoldByUserId` is the authenticated operator; `CashSessionId`, `DeviceRegistrationId` are recorded from the session/request context. Device linkage uses optional request `DeviceRegistrationId` or the validated `X-Device-Registration-Id` header context; explicit device ids must reference an active registered device compatible with the store/branch (`device_registration_invalid`). Held bills store an optional validated device id too. Expense documents have no device column; their device linkage is recorded through request context/audit metadata.
- Optional `SaleDateUtc` backdating must not be in the future (`posting_date_invalid`) and its store-local business date must fall in an existing open fiscal period (`period_not_open`); the journal `PostingDate`, stock movement time, ledger entries, payments, and cash rows carry the resolved sale timestamp/business date as applicable, while `CreatedAtUtc`/audit timestamps stay at actual server time.
- Successful sale/stock-adjustment/count decrements evaluate reorder levels and create in-app `LOW_STOCK` notifications for active store Owners, deduplicating unread alerts per owner/branch/product. Minimum-sale and credit-limit checks apply before posting.
- `CostOfGoodsSoldPaisa = sum(line CostOfGoodsSoldPaisa)` where each line's COGS is `ValuePaisa(line BaseQuantityMilli, current branch average before that line's issue)`; lines of the same product are issued sequentially in line order so the last line may see the average reset if stock reaches zero.

### 5.2 Journal entry

Let `R = Subtotal - LineDiscountTotal - InvoiceDiscount` (net revenue), `T = TaxTotal`, `G = GrandTotal = R + T`, `P = PaidTotal`, `A = AdvanceApplied`, `C = Credit`, `Cogs = CostOfGoodsSoldPaisa`, and `Inv` = Inventory control account. For a sale with a `CustomerId`, posts the customer id on AR lines; for a walk-in, AR lines carry no party tag.

| Line | Account | Debit | Credit | Party tag |
|---|---|---|---|---|
| 1 | Accounts Receivable (Customer Control) | `G` | | CustomerId if identified |
| 2 | Sales Revenue | | `R` | |
| 3 | Tax Payable (if `T > 0`) | | `T` | |
| 4 | Cost of Goods Sold | `Cogs` | | |
| 5 | Inventory | | `Cogs` | |

- Debits = `G + Cogs`; credits = `R + T + Cogs = G + Cogs`. Balanced.
- If `T = 0`, omit line 3. If `Cogs = 0`, omit lines 4-5. If the whole entry would have zero value (free zero-cost sale), no journal is created; such a document must still be flagged/closed without pretending a zero journal exists (journals require positive total).
- Each external `Payment` with `Purpose = SaleReceipt` posts its own journal: **Debit** the tender account linked by `PaymentMethod.AccountId`, **Credit** Accounts Receivable for `Payment.Amount` (tagged with `CustomerId` if the sale has one). For a walk-in sale, the AR debit from the sale and the AR credits from its receipts net to zero, which is intended: only identified-customer residual balances remain in AR and reconcile to the customer subledger.
- Advance application has no separate journal line in this model: the full `G` debit to AR is reduced by `P` credits, leaving `A + C` as the net receivable increase; `A` is absorbed against the customer's existing negative balance.

### 5.3 Subledger and cash effects

- If a customer is identified, insert one `CustomerLedgerEntries` row: `EntryType = CreditSale`, debit `G`, `DocumentType = Sale`, document id/number, `JournalEntryId` = the sale journal, running balance from the previous balance. For each external receipt, insert `EntryType = PaymentReceived`, credit `Payment.Amount`, `PaymentId`, `JournalEntryId` = that payment's journal. No ledger row is created for `AdvanceApplied`.
- If `CustomerId` is null, no customer ledger rows are created.
- For each cash-drawer payment, insert one `CashTransactions` row (`TransactionType = SaleReceipt`, `Direction = In`, `AmountPaisa = Payment.AmountPaisa`, `PaymentId`, `SaleId` as source, `CashSessionId`, `CashRegisterId` from the session). `TenderedAmountPaisa` and `ChangePaisa` are recorded on `Payments`/`Sales`, not as separate cash movements; the drawer's expected cash increases by the net applied amount.

### 5.4 Held bills

- A held bill parks a cart (`HeldSales`/`HeldSaleItems`) with a unique branch `HoldNumber`, customer, line snapshots, discounts/totals and operator. Holding, resuming or voiding has **no** stock, cash, payment, ledger or journal effect.
- Only a `Held` bill can be resumed; resume marks it `Resumed` and returns its stored lines/totals for checkout. Checkout with `HeldSaleId` requires the bill to be `Resumed`, then marks it `Completed` inside the sale posting transaction; repeated checkout is rejected (`held_sale_invalid`).
- Voiding marks the bill `Voided`; voided/completed/expired bills are excluded from active held-bill lists and cannot resume (`held_sale_expired`). `sales.hold` is required for hold/resume/void; cashiers see only their own held bills unless `sales.view.all` is granted.

### 5.5 Full sale reversal

- `POST /api/sales/{id}/reverse` requires `sales.cancel` and posts a full sale return for all remaining returnable quantities, marks the original sale `Reversed` when fully returned, restores/uses return inventory and refund flows, and uses the unique sale-return/reversal audit trail. Direct edits/deletes of posted sales remain forbidden. External refunds are capped by paid/advance capacity and unpaid value becomes customer credit (section 7, ADR-035).

## 6. Purchases

### 6.1 Posting validation

- At least one line; positive quantity; costs and discounts non-negative; line net = gross - line discount; line total = net + tax; line discount <= gross.
- `GrossTotalPaisa = sum(GrossCostPaisa)`, `LineDiscountTotalPaisa = sum(LineDiscountPaisa)`, `TaxTotalPaisa = sum(TaxPaisa)`, `GrandTotalPaisa = GrossTotal - LineDiscountTotal - InvoiceDiscount + TaxTotal`.
- Invoice discount is allocated across lines pro rata to line net cost (after line discounts), with rounding remainder to largest lines. Each line's carrying cost = `LineTotal - allocated invoice discount`. `PurchaseItem.BaseUnitCostMicroPaisa = round(carrying cost * 1,000,000,000 / BaseQuantityMilli)`. The sum of the carrying costs posted to Inventory equals `GrandTotalPaisa` exactly.
- Settlement: `GrandTotal = PaidTotal + AdvanceApplied + Credit`. `PaidTotal` is the sum of `SupplierPayment` (MoneyOut) payments linked to this purchase; `AdvanceApplied` consumes a negative supplier balance; `Credit` increases supplier payable.
- Duplicate supplier invoice numbers for the same supplier are rejected when `SupplierInvoiceNumber` is provided (filtered unique index); API returns HTTP 409 / `supplier_invoice_duplicate`.
- Inventory carrying cost includes non-recoverable purchase tax in the implemented working model (see 6.4).
- Purchase date/received time recorded in UTC; supplier and lines active; document number allocated for `Purchase`. Cash tenders in purchases are subject to the drawer availability guard (section 12).

### 6.2 Journal entry

Let `G = GrandTotal`, `Cogs` not applicable, `Inv` total carrying cost = `G` under the non-recoverable-tax model.

| Line | Account | Debit | Credit | Party tag |
|---|---|---|---|---|
| 1 | Inventory | `G` | | |
| 2 | Accounts Payable (Supplier Control) | | `G` | SupplierId |

- Each external payment with `Purpose = SupplierPayment` posts: **Debit** Accounts Payable `Payment.Amount` (tagged SupplierId), **Credit** the tender account (`PaymentMethod.AccountId`).
- Advance application is implicit: AP is credited for full `G` and debited for `P`; net credit is `A + C`, and `A` reduces the supplier's negative (advance) balance.
- Supplier ledger: `CreditPurchase` credit for full `G` linked to the purchase and journal; `PaymentMade` debit for each external payment linked to that payment/journal. No separate entry for `AdvanceApplied`.

### 6.3 Stock effects

For each line, in line order: create a `StockMovement` (`Purchase`, In, base quantity, actual unit cost micro = `BaseUnitCostMicroPaisa`, total cost = line carrying cost, balance after), and update `StockBalances` with `WeightedAverageCost.ApplyReceipt` using existing quantity/average and received quantity/carrying cost. Per-line `TotalCostPaisa` sums exactly to `GrandTotalPaisa`. Batch/expiry-tracked purchase lines require batch details, create/increment the branch batch and link the stock movement to it; non-batch-tracked products reject batch details.

### 6.4 Tax treatment **[OPEN]**

Implemented working default: purchase tax is **non-recoverable** and capitalized into inventory (`BaseUnitCostMicroPaisa` includes tax; inventory debit equals `GrandTotal`). If the store is sales-tax registered and can claim input tax, the rule must change: debit a separate `Input Tax Receivable` asset for recoverable tax, debit Inventory only with net-of-recoverable-tax cost, and credit AP with `GrandTotal`. Confirming the store's tax status remains open; the schema already stores `TaxPaisa`/`TaxRateBasisPoints` separately, so the data supports either treatment.

## 7. Sale returns (credit notes)

- A sale return references the original `Sale` and its `SaleItem` lines; only posted, non-fully-returned sales may be returned. Cumulative returned selected quantity across prior returns for each `SaleItem` may not exceed the originally sold quantity (application check inside the immediate transaction).
- Return quantity is positive, converted using the original line's conversion snapshot, and may not exceed the remaining returnable quantity. Return price, line discount and tax rate come from the original sale line; the return line's gross minus its pro-rata original line discount is taxed at the original tax rate, and the original invoice-discount share (allocated to the sale line by `DiscountAllocator`) is prorated across returned quantity with the remaining share taken on the final full return, so header `SubtotalPaisa` is net revenue reversed after all original discounts. Batch-tracked restocked returns restore each consumed batch allocation in sale-allocation order.
- Header: `GrandTotalPaisa = SubtotalPaisa + TaxTotalPaisa = RefundedPaisa + CreditPaisa`.
- Implemented policy: `CreateSaleReturnRequest.RefundMethodId` present refunds up to the remaining paid capacity `min(GrandTotal, PaidTotal + AdvanceApplied) - priorPostedRefunds` externally via a `SaleRefund` (MoneyOut) payment; any excess return value becomes customer credit. `RefundMethodId` omitted sets `RefundedPaisa = 0` and credits the identified customer for the full `GrandTotal` (`CreditPaisa = GrandTotal`). `CreditPaisa > 0` requires `CustomerId`; a walk-in return must provide a refund method within paid capacity (`walk_in_refund_required` / `refund_exceeds_paid_amount`). The API does not expose a split refund-plus-credit request; excess automatically becomes credit for identified customers. Refund method requiring reference requires `RefundReferenceNumber`.
- `SaleReturnItems.RestockInventory` defaults true: good resalable goods go back into stock when the product is stock-tracked. If false (damaged/used/expired) or product not stock-tracked, no stock movement and `InventoryCostRestoredPaisa` is 0. For restocked lines, `UnitCostMicroPaisa` = original `SaleItem.UnitCostMicroPaisa`, and `InventoryCostRestoredPaisa = ValuePaisa(BaseQuantityMilli, UnitCostMicroPaisa)`.
- Posting requires an original sale in the same branch; return document number is allocated for `SaleReturn`.
- For restocked lines create `StockMovement` (`SaleReturn`, In, original cost) linked to restored batch(es) and blend into `StockBalances` using `ApplyReceipt`. For non-restocked lines, no inventory movement or batch restore.
- COGS reversal = sum of restored inventory cost; debit Inventory, credit Cost of Goods Sold for that amount.

### 7.1 Journal entry

Let `Rr = SubtotalPaisa` (net return revenue excluding tax), `Tr = TaxTotalPaisa`, `Gr = Rr + Tr`, `Cr = InventoryCostRestoredPaisa`, `Rf = RefundedPaisa`.

| Line | Account | Debit | Credit | Party tag |
|---|---|---|---|---|
| 1 | Sales Returns (contra-revenue) | `Rr` | | |
| 2 | Tax Payable (if `Tr > 0`) | `Tr` | | |
| 3 | Accounts Receivable (Customer Control) | | `Gr` | CustomerId if identified |
| 4 | Inventory (if `Cr > 0`) | `Cr` | | |
| 5 | Cost of Goods Sold (if `Cr > 0`) | | `Cr` | |

- Debits = `Rr + Tr + Cr = Gr + Cr`; credits = `Gr + Cr`. Balanced.
- Each external refund `Payment` with `Purpose = SaleRefund` posts: **Debit** Accounts Receivable `Payment.Amount` (tagged with the return's CustomerId if any), **Credit** tender account. For identified customers, the return's AR credit `Gr` minus refund AR debits `Rf` leaves `CreditPaisa` as the net credit to the customer. For walk-in returns, AR is untagged and nets to zero.
- Customer ledger (identified customer only): `SalesReturn` credit `Gr` linked to the return and journal; `RefundPaid` debit for each external refund, linked to payment and journal. No ledger entry exists for `CreditPaisa` separately (it is the residual). For walk-in, no ledger rows.
- Cash-drawer refunds create `CashTransactions` (`SaleRefund`, Out, `AmountPaisa = Payment.Amount`, `PaymentId`, `SaleReturnId`, `CashSessionId`), require an open cash session and require sufficient expected drawer cash (`insufficient_cash` otherwise). The return is not complete until inventory, ledger, journal and cash rows all commit together.

## 8. Purchase returns (supplier debit notes) — implemented for credit returns

Purchase returns are implemented through `POST /api/purchases/{id}/returns`, `PurchasingService.CreatePurchaseReturnAsync`, and the desktop Purchases page, including batch/expiry-tracked lines, optional negotiated credits and selected-batch return.

- References the original `Purchase` and `PurchaseItem` lines; cumulative returned base quantity per item may not exceed purchased base quantity minus previous non-reversed returns. Supplier credit for the return is determined from the original line cost/discount/tax (with original invoice discount allocated cumulatively with final remainder) and stored as `SubtotalPaisa`, `TaxTotalPaisa`, `GrandTotalPaisa = Subtotal + Tax`. Optional `NegotiatedCreditPaisa` must be positive and may not exceed the calculated return value (`negotiated_credit_invalid`); the reduction is applied to header subtotal first and then tax, so `GrandTotal = Subtotal + Tax` remains satisfied and `GrandTotal` equals the negotiated credit.
- Inventory relief is at the **current weighted-average cost**, not original purchase cost: per line `InventoryUnitCostMicroPaisa` = branch/product average at posting; `InventoryValueRemovedPaisa = ValuePaisa(BaseQuantityMilli, average)`. Header `InventoryValueRemovedPaisa = sum(lines)`. Stock availability is checked cumulatively across all lines of the same product in the request before posting so a duplicate-product return can never drive stock negative (`insufficient_stock` with rollback).
- `PurchasePriceVariancePaisa = GrandTotalPaisa - InventoryValueRemovedPaisa`. Positive means supplier credit exceeds inventory carrying value (credit to variance); negative means inventory relief exceeds supplier credit (debit to variance).
- Settlement: `GrandTotal = RefundReceived + Credit`, where `GrandTotal` is the calculated return value or negotiated credit when supplied. A return may record a supplier refund (`RefundMethodId`/`RefundAmountPaisa`); the refund is capped by `GrandTotal` and the remainder reduces supplier payable or creates a supplier advance. Returns are on the purchase's branch/store and allocate a `PurchaseReturn` number inside the transaction. A purchase becomes `Reversed` when cumulative returned quantities for all lines equal purchased quantities.

### 8.1 Journal entry

Let `G = GrandTotalPaisa`, `V = InventoryValueRemovedPaisa`, `P = PurchasePriceVariancePaisa = G - V`, `Rf = RefundReceivedPaisa`.

| Line | Account | Debit | Credit | Party tag |
|---|---|---|---|---|
| 1 | Accounts Payable (Supplier Control) | `G` | | SupplierId |
| 2 | Inventory | | `V` | |
| 3a | Purchase Price Variance (when `P > 0`) | | `P` | |
| 3b | Purchase Price Variance (when `P < 0`) | `-P` | | |

- Check balance: when P >= 0, debits `G`, credits `V + P = G`. When P < 0, debits `G + (-P) = V`, credits `V`. Balanced.
- Each external refund `Payment` (`SupplierRefund`, MoneyIn) posts: **Debit** tender account `Payment.Amount`, **Credit** Accounts Payable `Payment.Amount` tagged SupplierId. Supplier ledger: `PurchaseReturn` debit `G`; `RefundReceived` credit `Rf` for each refund. Net supplier effect = debit `G - Rf = CreditPaisa`, reducing payable or creating supplier advance.
- For cash refunds, create `CashTransactions` (`SupplierRefund`, In, amount, `PaymentId`, `PurchaseReturnId`, `CashSessionId`). Cash payments to suppliers are `SupplierPayment` MoneyOut and use the same cash-session rules.
- Inventory: create `StockMovement` (`PurchaseReturn`, Out, current average, total cost `V`, balance after) and update `StockBalances` (average unchanged unless depleted to zero). Batch/expiry-tracked returns consume the selected batch (validated for branch/product/remaining quantity) and reversal restores that batch. A purchase return may record a supplier refund (`RefundReceived`, including cash/bank via `SupplierRefund` money-in) within the negotiated/return credit cap and posted purchase returns can be reversed through a linked mirror return; cumulatively full reversal marks the original purchase `Reversed`.

## 9. Payments, tenders and cash drawer

Implemented paths: sale receipts/refunds, customer receipts (on-account/advance), supplier payments, purchase tender payments, supplier refunds, expense reversals and standalone customer receipt/supplier payment reversals. Document-linked sale/purchase payments must be reversed through their owning document reversal (`payment_not_standalone`). Split refund+credit sale returns are implemented through the capped external-refund rule where excess return value becomes customer credit.

### 9.1 Unified `Payments` table

`Payments` holds every external money movement. `Purpose` and `Direction` are constrained by `CK_Payments_PurposeDirection`:

| Purpose | Direction | Required links | Meaning |
|---|---|---|---|
| `SaleReceipt` | MoneyIn | `SaleId` (and `CustomerId` if the sale has one) | Tender received against a sale |
| `SaleRefund` | MoneyOut | `SaleReturnId` (and its `CustomerId` if any) | Refund paid for a sale return |
| `CustomerReceipt` | MoneyIn | `CustomerId` | Collection on account or advance from customer |
| `CustomerRefund` | MoneyOut | `CustomerId` | Refund of customer credit/advance |
| `SupplierPayment` | MoneyOut | `SupplierId`; optionally `PurchaseId` when paying a purchase | Payment to supplier; may be on-account |
| `SupplierRefund` | MoneyIn | `SupplierId`; optionally `PurchaseReturnId` when refunding a return | Refund received from supplier |

- Payment amount is always > 0. A payment has exactly one tender method; split tenders create multiple `Payments` rows (same document/parent links, different methods/amounts).
- `TenderedAmountPaisa` is only for cash-drawer tenders: amount handed over before change, `>= AmountPaisa`. It is informational; applied amount is `AmountPaisa`.
- Every `Payment` gets a unique `DocumentNumber` allocated with `DocumentType.Payment` in its branch transaction, is immutable after posting, and displays in its own receipt if needed.
- `ReferenceNumber` is required when `PaymentMethod.RequiresReference` is true (e.g., card/bank/wallet transaction id).
- `PaymentMethod.Kind`: Cash methods must have `IsCashDrawer = true` and map to a cash drawer ledger account; non-cash methods map to bank/wallet clearing accounts. Only cash-drawer methods create `CashTransactions` and require an open `CashSession`.
- `CashTransactions` type/direction mapping: `SaleReceipt`/`SaleReceipt In`, `SaleRefund`/`SaleRefund Out`, `CustomerReceipt`/`CustomerReceipt In`, `CustomerRefund`/`CustomerRefund Out`, `SupplierPayment`/`SupplierPayment Out`, `SupplierRefund`/`SupplierRefund In`. Amount = applied `Payment.AmountPaisa`; link PaymentId and source document.

### 9.2 Journal entries for payments

All payments debit/credit Accounts Receivable or Accounts Payable against the tender account (`PaymentMethod.AccountId`), tagged with the party where applicable:

- SaleReceipt (customer sale): Debit Tender, Credit AR (CustomerId); walk-in sale: Debit Tender, Credit AR (untagged).
- SaleRefund: Debit AR (customer or untagged), Credit Tender.
- CustomerReceipt: Debit Tender, Credit AR (CustomerId); customer ledger `PaymentReceived` credit.
- CustomerRefund: Debit AR (CustomerId), Credit Tender; customer ledger `RefundPaid` debit.
- SupplierPayment: Debit AP (SupplierId), Credit Tender; supplier ledger `PaymentMade` debit.
- SupplierRefund: Debit Tender, Credit AP (SupplierId); supplier ledger `RefundReceived` credit.

On-account customer receipt increases customer credit (balance becomes more negative); on-account customer refund reduces credit/increases receivable. On-account supplier payment reduces payable or creates a supplier advance (balance more negative); supplier refund reduces payable or consumes advance.

### 9.3 Reversal of payments

A posted payment is never edited or deleted. Reverse it with a new `Payments` row with the opposite economic direction, the appropriate opposite `Purpose` allowed by the check constraint (`SaleReceipt` <- `SaleRefund`/`CustomerRefund`, `CustomerReceipt` <- `CustomerRefund`, `SupplierPayment` <- `SupplierRefund`, `SupplierRefund` <- `SupplierPayment`, `SaleRefund` <- `SaleReceipt`, `CustomerRefund` <- `CustomerReceipt`/`SaleReceipt`), `ReversalOfPaymentId` pointing to the original, positive amount, and mirrored ledger/journal/cash entries (cash transaction uses `ReversalOfCashTransactionId`). The original payment changes `Status` to `Reversed`; its amounts and links never change. The filtered unique index on `ReversalOfPaymentId` guarantees at most one reversal. Standalone `CustomerReceipt` and `SupplierPayment` rows can be reversed through `POST /api/payments/{id}/reverse` (`payments.reverse`) by an operator with access to the party; document-linked payments are rejected with `payment_not_standalone` and must be reversed by the linked sale/return/purchase workflow. A reversal cannot itself be reversed.

## 10. Expenses

- An expense has one `ExpenseCategory` (which supplies the expense ledger account `ExpenseAccountId`) and one `PaymentMethod` (which supplies the credit account), positive amount, description and optional payee/reference. Implemented API `POST /api/expenses` and desktop Cash & Expenses page post expenses.
- Journal: **Debit** `ExpenseCategory.ExpenseAccountId` `AmountPaisa`; **Credit** `PaymentMethod.AccountId` `AmountPaisa`.
- Expenses do **not** create `Payments` rows (PaymentPurpose has no expense value). If the payment method is a cash drawer, create one `CashTransactions` row (`ExpensePayment`, Out, `AmountPaisa`, `ExpenseId`, `CashSessionId`, source document = `Expense`), require an open cash session and sufficient expected drawer cash (`insufficient_cash`). Non-cash expenses credit the bank/wallet clearing account with no cash transaction.
- Posted expenses are immutable. `POST /api/expenses/{id}/reverse` (`expenses.reverse`) creates a linked `Expense` with `ReversalOfExpenseId`, mirrored journal, optional mirrored cash transaction (cash-in for a cash expense with a history link), and marks the original `Status = Reversed`. The reversal's `ReversalOfExpenseId` is unique and a reversed expense cannot be reversed again; the reversal document number is allocated with `DocumentType.Expense`.
- Expenses accept optional `expenseDateUtc` backdating under the same approved policy as sales (not future, existing open fiscal period must cover its business date; no auto-created period). Successful expense posting writes an in-app `EXPENSE_RECORDED` notification to active store Owners (branch-scoped, `Status = Sent`) and records device context in audit metadata because `Expenses` has no device column.

## 11. Stock adjustments, stock counts and transfers

**Implementation status:** manual stock adjustments (`Increase`, `Decrease`, `Damage`, `Expiry`), physical stock count reconciliation and inter-branch stock transfers (draft/dispatch/receive) are implemented through `/api/inventory/adjustments`, `/api/inventory/counts/reconcile`, `/api/inventory/transfers` and the desktop Inventory page. Product creation with a positive opening quantity posts an `Opening` stock adjustment (inbound `Opening` movement, weighted-average receipt, journal to `3100` Opening Balance Equity) inside the product save transaction.

### 11.1 Stock adjustments

- An adjustment header has type `Opening`, `Increase`, `Decrease`, `Damage`, `Expiry` or `Correction`, at least one item with positive base/selected quantity, and a reason. It is posted from `Draft`; posted adjustments cannot be edited or deleted. A number is allocated only at posting (draft rows may hold a provisional empty number until posting; unique index still prevents collisions with posted documents **[OPEN]** draft numbering policy).
- For increases/opening: item `UnitCostMicroPaisa` and `TotalCostPaisa` are supplied (opening stock cost is typically the purchase cost or fair value). Create inbound movements (`Opening` for type Opening, `AdjustmentIncrease` for Increase/Correction increase), set balance average via `ApplyReceipt`, and journal: Debit Inventory `TotalCost`; Credit Opening Balance Equity for `Opening` type, or Inventory Adjustment Gain for other increases.
- For decreases/damage/expiry: validate enough stock for each line, use current weighted-average cost for `UnitCostMicroPaisa`/`TotalCostPaisa` (reject a supplied cost that does not match the current average unless a cost override permission exists), create outbound movements (`AdjustmentDecrease`, `Damage`, `Expiry`), journal: Debit Inventory Write-Off (or separate Damage/Expiry expense accounts if added) `TotalCost`; Credit Inventory.
- Journal header `DocumentType = StockAdjustment`, source document = adjustment; each item produces one movement and one journal line detail (one journal header per adjustment with total debits/credits). Zero-total-cost adjustments create no journal (journals require positive value).
- Reversal: `StockAdjustment` with `ReversalOfAdjustmentId` unique and opposite type; reverse movements via `ReversalOfMovementId`, mirror journal; mark original `Reversed`. Conditional trigger prevents deletion of anything not Draft.

### 11.2 Stock counts

- A count starts `Draft`/`Counting`; items record `SystemQuantityMilli` snapshot, nullable `CountedQuantityMilli`, `VarianceQuantityMilli = Counted - System`, and current cost. Blank count means not yet counted and cannot be posted.
- Posting a count: validate all items have counted quantities, no duplicate product/batch rows; create one linked `StockAdjustment` (type `Correction` or dedicated variance logic) holding only nonzero variance lines, using current weighted-average cost for both gains and losses; movements use `StockCountGain`/`StockCountLoss`; post the adjustment journal using Inventory Adjustment Gain (for net gain) or Inventory Write-Off (for net loss) as appropriate. Header stores `StockAdjustmentId` (filtered unique ensures one adjustment per count) and `PostedAtUtc`/`PostedByUserId`.
- No financial effect for zero-variance counts; no adjustment is needed. Posted counts cannot be deleted (trigger) or edited. Reversal is by reversing the linked adjustment; the `StockCounts` record remains as audit evidence.

### 11.3 Stock transfers

- A transfer has different `FromBranchId` and `ToBranchId` in the same store, at least one item, and header status `Draft -> InTransit -> Partial -> Received` (or `Cancelled` from `Draft`/`InTransit`). Only draft transfers can be edited; once dispatched, items are frozen (database trigger blocks deletion of non-draft headers; application blocks edits).
- Dispatch: the operator's active branch must equal `FromBranchId`; validate source stock per item (including selected batch or FEFO allocation), compute cost at source current weighted average, store `InventoryUnitCostMicroPaisa`/`UnitCostMicroPaisa` and total cost on item, create `TransferOut` movements linked to source batch(es) and reduce source balances/batch quantities, post a balanced journal Dr `1210 Inventory In Transit` / Cr `1200 Inventory` at total cost, set `DispatchedAtUtc`/`DispatchedByUserId`/`Status = InTransit`, and allocate the number with `StockTransfer` inside the immediate transaction.
- Receipt at destination (full or partial): the operator's active branch must equal `ToBranchId`; only an `InTransit` or `Partial` transfer with positive remaining quantity is receivable, and per-line received quantities are derived from `TransferIn` movements without exceeding dispatched quantity. Each receipt creates/receives destination batch(es) from source batch metadata without mutating the source dispatch batch link on `StockTransferItem`, creates `TransferIn` movements at the allocated carrying cost, blends into destination `StockBalances` via `ApplyReceipt`, and posts a balanced journal Dr `1200 Inventory` / Cr `1210 Inventory In Transit`. Partial receive allocates remaining cost proportionally using `Int128` with the final receipt absorbing rounding remainder and sets status `Partial`; a full receipt settles remaining cost, sets `ReceivedAtUtc`/`ReceivedByUserId` and status `Received`. Over-receipt and duplicate receipt on a received transfer are rejected (`transfer_receive_exceeds_remaining`/`transfer_not_receivable`).
- Cancellation: only the source branch may cancel a `Draft` or `InTransit` transfer (wrong branch `transfer_branch_mismatch`; other statuses `transfer_not_cancellable`). Cancelling a draft posts no stock/accounting movement; cancelling an in-transit transfer restores source weighted-average stock and source batch remaining quantity for the unreceived dispatched quantity (without increasing previously received destination quantities), posts `TransferCancelled` movement(s), reverses the remaining inventory/in-transit journal and prevents further receipt. `Partial`/`Received` transfers cannot be cancelled.
- Transfers use company-level `1210 Inventory In Transit` between dispatch and receive while branch stock balances move quantity and value between branches.
- No negative stock is allowed at either branch; batch-tracked items preserve batch identity and remaining quantities through dispatch/receive, while destination batches are created independently so repeated partial receipts and source cancellation can reconcile remaining in-transit quantities.

## 12. Cash sessions and end-of-day

- A `CashRegister` belongs to a branch and may be tied to a device. Only one `Open` session per register is allowed (filtered unique index `UX_CashSessions_OneOpenSessionPerRegister`). Implemented API: `POST /api/cash/open`, `POST /api/cash/close`, `GET /api/cash/status`; desktop Cash & Expenses page.
- Opening a session requires a unique `DocumentNumber` (`DocumentType.CashSession`), opening float >= 0, and `OpenedByUserId`. When opening float is > 0, it is recorded as a `CashTransactions` row (`OpeningFloat`, In, amount) linked to the session; zero float creates no transaction row. Default seed opens an initial zero-float session `CS-{year}-000001`.
- During an open session, every cash-drawer `Payment` and cash `Expense` must carry that `CashSessionId` and create its `CashTransaction` in the same transaction. A cash payment/expense without an open session is rejected (`cash_session_required`). Non-cash tenders and expenses have `CashSessionId` null.
- Expected cash is the sum of all posted `CashTransactions` for the session (`sum(In) - sum(Out)`, including `OpeningFloat`); expected cash starts from zero rather than adding opening float separately (avoiding double counting). Implemented `PostingSupport.EnsureCashAvailableAsync` rejects any cash-out posting (cash purchase tender, supplier payment, cash expense, cash sale refund) when expected drawer cash is less than the amount, with validation code `insufficient_cash`; the check and posting share the same immediate transaction.
- On close: require counted cash >= 0 and expected cash >= 0 (a negative expected drawer is rejected with `cash_drawer_overdrawn`, instructing the operator to record cash receipts before closing rather than failing at the schema constraint). Set `ExpectedCashPaisa`, `CountedCashPaisa`, `DifferencePaisa = Counted - Expected`, `ClosedAtUtc`, `ClosedByUserId`, `Status = Closed`. Once closed, no cash transaction may reference the session (application check inside the transaction).
- Implemented variance accounting: difference != 0 posts a balanced journal with system account `5200` Cash Over/Short as expense-normal: shortage (`difference < 0`) Debit `5200` / Credit `1000` Cash in Drawer for `-difference`; overage (`difference > 0`) Debit `1000` / Credit `5200` for `difference`. No `CashTransaction` is forced by the schema; the drawer GL is reconciled to counted cash via this journal. Zero difference creates no journal. Final classification remains subject to accountant sign-off (ADR-029).
- Cash session close does not delete or modify payments or cash transactions; it only closes the header and, when needed, posts the variance journal. Closed-session history remains visible via `GET /api/cash/status` / persisted session rows.
- Detailed end-of-day report (`GET /api/reports/end-of-day?date=yyyy-MM-dd`, desktop Reports with printable HTML export): reports sales count/total, returns, net revenue, COGS/gross profit, day expenses (including reversals), net profit, receivables, payables, inventory value, low-stock items, payment-method in/out/net summaries and expense detail for the store-local business date. Its cash-session section selects the latest cash session overlapping that date (rather than always the currently open session); `cashSessionOpen` is true only when that overlapping session is open, and expected cash is that session's opening float plus all its cash movements before the end of the selected business date. If no session overlaps the date, opening float and expected cash are zero. On a current date with an open session, it shows the live current drawer position.
- Customer and supplier statements (`GET /api/reports/customers/{id}/statement`, `/suppliers/{id}/statement`, desktop Reports with printable self-contained HTML export) use store-local start/end date boundaries, validate date format/order and maximum range, show opening balance before the from date, and recompute chronological running balances for lines within the range. Exported statement/EOD HTML includes `<html lang="...">` and `dir="rtl"` for Urdu/Sindhi or `dir="ltr"` otherwise; desktop output files are written under `MyDocuments\KiryanaPOS\Statements` and `MyDocuments\KiryanaPOS\EndOfDay`.

## 13. Journals, chart of accounts and control reconciliation

### 13.1 Double-entry rules

- Every `JournalEntry` must have at least two lines, `TotalDebitPaisa = TotalCreditPaisa > 0`, and each line must have exactly one positive debit or credit amount. The header totals must equal the sum of its line debits/credits (application-enforced in the same transaction; DB check enforces the header formula and line single direction, not the cross-row sum).
- Every line references an active `Account` (system accounts cannot be soft-deleted) and optional CustomerId/SupplierId for control-account lines. Only AR/AP control lines may carry party ids; party-tagged debits/credits must equal the corresponding subledger movement totals.
- Journal posting date must fall inside an `Open` `FiscalPeriod` for the store; closed periods reject new journals (including reversals; reversals post in the current open period and reference the original). Missing open periods are rejected with `period_not_open` rather than auto-created; closed periods reject with `period_closed`. Document number is allocated with `DocumentType.JournalEntry`.
- `SourceDocumentType`, `SourceDocumentId`, `SourceDocumentNumber` identify the originating business document; every posted financial document must have a journal (within the zero-total exception noted above). Reversals set `ReversalOfJournalEntryId` unique and mark the original `Status = Reversed`; reversal lines post the exact opposite account/amounts and reverse memo semantics.
- `JournalEntry.PostedByUserId` is the authenticated poster; `PostedAtUtc`/`EntryDateUtc` are UTC server time; `PostingDate` is the store-local business date converted to a date.

### 13.2 System chart of accounts (seeded working defaults)

`StoreSetupSeeder` seeds these system accounts on a fresh store; the approved demo policy accepts the current seeded classification (including `4300` Purchase Price Variance and `5200` Cash Over/Short), while final production codes/classification remain open for accountant sign-off (ADR-029):

| Code seeded | Name | Type | Normal | Control/system | Used for |
|---|---|---|---|---|---|
| 1000 | Cash in Drawer | Asset | Debit | System/control | Cash payment methods (`IsCashDrawer`) |
| 1010 | Card Clearing | Asset | Debit | Control per method | Card payment method |
| 1020 | Bank Clearing | Asset | Debit | Control per method | Bank transfer payment method |
| 1030 | Wallet Clearing | Asset | Debit | Control per method | Mobile wallet payment method |
| 1090 | Other Clearing | Asset | Debit | Control per method | Other non-cash methods |
| 1100 | Accounts Receivable | Asset | Debit | Customer control | Customer subledger (full invoice debits, payment/refund credits) |
| 1200 | Inventory | Asset | Debit | System/control | Perpetual weighted-average inventory value |
| 2000 | Accounts Payable | Liability | Credit | Supplier control | Supplier subledger (full purchase credits, payments debits) |
| 2100 | Tax Payable | Liability | Credit | System | Output tax collected, net of tax reversed on returns **[OPEN tax]** |
| 3000 | Owner's Equity | Equity | Credit | Optional | Capital contributions |
| 3100 | Opening Balance Equity | Equity | Credit | System | Opening stock and opening party balances |
| 4000 | Sales Revenue | Income | Credit | System | Net merchandise revenue after discounts (before invoice discount as implemented) |
| 4100 | Sales Returns | Income (contra) | Debit | System | Net sales return value excluding tax |
| 4200 | Inventory Adjustment Gain | Income | Credit | System | Stock increases other than opening/purchase |
| 4300 | Purchase Price Variance | Expense/income working default **[OPEN final classification]** | Credit/debit | System | Difference between supplier return credit and inventory value removed; may carry debit or credit balance |
| 5000 | Cost of Goods Sold | Expense | Debit | System | COGS at weighted average; restored on restock returns |
| 5100 | Inventory Write-Off | Expense | Debit | System | Decreases, damage, expiry, count losses |
| 5200 | Cash Over / Short | Expense | Debit/credit | System | Shortage debit, overage credit on cash session close |
| 6000 | Rent Expense | Expense | Debit | `RENT` category | Rent expenses |
| 6100 | Utilities Expense | Expense | Debit | `UTIL` category | Utilities expenses |
| 6200 | Salaries Expense | Expense | Debit | `SAL` category | Salaries expenses |
| 6300 | Transport Expense | Expense | Debit | `TRANS` category | Transport expenses |
| 6400 | Other Expenses | Expense | Debit | `OTHER` category | Other expenses |

- Final production codes/names, whether Purchase Price Variance and Cash Over/Short are income or expense accounts, whether tax is recoverable, and whether branch-level accounts are required remain open for store/accountant approval; current workflows post against the seeded defaults above and the client demo uses the approved classification.
- Finance administration (`finance.manage`, desktop Settings): accounts can be listed and customized with parent-account hierarchy. System accounts remain protected from code/type/normal-balance/parent/active changes (`system_account_protected`); duplicate codes, hierarchy cycles and deactivating control/system or journal-used accounts are rejected. Fiscal periods can be created/edited while open with non-overlapping inclusive date ranges; editing a closed period is rejected (`period_closed`). Closing is manual and ordered so newer open periods must be closed first (`fiscal_period_close_order`). Reopening a closed period is rejected if it would overlap another period (`fiscal_period_overlap`). These operations write before/after audit JSON where applicable.
- Control account reconciliation: at any time, for each customer, `sum(AR JournalLines tagged CustomerId)` over all posted journals equals `Customer.BalancePaisa` and equals the latest `CustomerLedgerEntries.BalanceAfterPaisa`. The same holds for suppliers and AP (with sign conventions: AR debit-positive; AP credit-positive). Walk-in sale/refund AR lines are untagged and net to zero per document; AR control balance therefore consists only of identified-customer balances. `WorkflowTests` assert journal balance and report/trial-balance tie-outs after implemented postings. Displayed customer/supplier statement running balances are recomputed chronologically and remain correct even with backdated rows inside the open period.
- Manual period close/reopen is implemented, but retained earnings rollover/system period-end closing entries and opening-balance import workflows remain later accounting milestones.

## 14. Document numbering

- Number sequences are keyed by `(BranchId, DocumentType, SeriesCode, PeriodKey)`. Allocate only within the immediate transaction that posts the document (`NumberSequenceAllocator.AllocateAsync`); if the transaction rolls back the number is not consumed. Sequence edits increment `RowVersion` and participate in optimistic concurrency.
- Format: `Prefix + PeriodKey + "-" + zero-padded NextNumber` when `PeriodKey` is non-empty; otherwise `Prefix + zero-padded NextNumber`. Example: `INV-` + period `2026` + `-` + `000001` => `INV-2026-000001`. Default padding is 6 and must be 1..12.
- Period key: `Never` -> empty; `Yearly` -> `yyyy`; `Monthly` -> `yyyyMM`; `Daily` -> `yyyyMMdd`, computed in the store's time zone at document time (default `Asia/Karachi`). `SeriesCode` defaults to `DEFAULT`; different terminals can use different series prefixes if a store wants per-terminal numbering; the unique key per branch/type/series/period prevents collisions. Terminal identity is also recorded on supported documents (`DeviceRegistrationId`).
- Document types with sequences: `Sale`, `SaleReturn`, `Purchase`, `PurchaseReturn`, `StockAdjustment`, `StockCount`, `StockTransfer`, `Payment`, `Expense`, `JournalEntry`, `CashSession`. Seeded defaults use yearly reset and prefixes `INV-` (Sale), `SR-` (SaleReturn), `PUR-` (Purchase), `PR-` (PurchaseReturn), `ADJ-` (StockAdjustment), `SC-` (StockCount), `TR-` (StockTransfer), `PAY-` (Payment), `EXP-` (Expense), `JV-` (JournalEntry), `CS-` (CashSession). `HeldSales.HoldNumber` is unique per branch but is not a `DocumentType`; its format is **[OPEN]** (proposed: separate hold counter or timestamp-based code).
- Sequence rows for a store/branch are created lazily by `NumberSequenceAllocator` on first allocation (using the document type's default prefix/reset/padding), then reused per branch/type/series/period; an inactive sequence is a configuration error, never a silent fallback to an unformatted number. Integration tests verify rollback returns numbers and concurrent terminals cannot duplicate.

## 15. Reversals, immutability and audit

- No physical delete of posted financial/inventory documents, lines, ledgers, movements, journals, payments, expenses, cash transactions or audit logs. 46 SQLite triggers and EF guards enforce this; application services also reject edits to posted rows. In addition to the original 31 append-only/delete guards, migration `20270101090000_AddConsistencyTriggers` adds 15 triggers that reject mutating posted financial/document fields on `Sales`, `Purchases`, `SaleReturns`, `PurchaseReturns`, `Payments`, `Expenses` and `JournalEntries`, reject reopening reversed rows (the `Purchases` reverse trigger is intentionally omitted because reversing a purchase return reopens the original purchase), and reject negative `StockBalances`/`ProductBatches` quantities.
- Reversal patterns:
  - Ledger documents with reversal links: `StockMovement.ReversalOfMovementId`, `CustomerLedgerEntries.ReversalOfEntryId`, `SupplierLedgerEntries.ReversalOfEntryId`, `Payments.ReversalOfPaymentId`, `CashTransactions.ReversalOfCashTransactionId`, `JournalEntries.ReversalOfJournalEntryId`, `Expenses.ReversalOfExpenseId`, `StockAdjustments.ReversalOfAdjustmentId`, `SaleReturns.ReversalOfSaleReturnId`, `PurchaseReturns.ReversalOfPurchaseReturnId`. Each link has a filtered unique index so a document can be reversed at most once. Reversal rows carry positive quantities/amounts and post the opposite direction/account/party effect; the original is marked `Status = Reversed` where the status enum has a Reversed value.
  - Sales and purchases have no dedicated reversal-id column. Full reversal is performed by a full return/credit note with the return link requirements, restoring stock/cost/payments as applicable, and setting the original `Sale.Status`/`Purchase.Status` to `Reversed`; partial corrections use partial returns. Sale reversal is implemented through `POST /api/sales/{id}/reverse` (`sales.cancel`); purchase reversal is implemented by returning all remaining quantities. Direct edits to posted amounts are never allowed. External refunds for credit sales are capped by paid/advance capacity; unpaid value becomes customer credit (section 7, ADR-035).
  - Reversal of a return uses the `ReversalOf...Id` self-FK on the return header; reversal entries/flags mirror the original return's postings and reference the original row.
- Audit logs are append-only; record authentication events, master data changes (before/after JSON, excluding secrets/hashes), posting/reversal actions, failed permission checks, and sequence/configuration changes. The shared request-context middleware propagates `X-Correlation-ID`, HTTP method/path/IP and validated device registration id onto audit rows where available; category/brand/store/finance/translation edits record before/after JSON (default JSON escaping, secrets excluded). Invalid/stale `X-Device-Registration-Id` headers are ignored for attribution rather than raising an API error; explicit request device ids are rejected by posting services when invalid. Secrets (password/token/refresh hashes) are never written to audit payloads.
- Soft-deleted masters keep history; reusing natural codes after soft deletion follows each master's unique index (most master codes are unique including deleted rows; `Branches` only allows head-office reuse of soft-deleted rows in its filtered index). Reactivate rather than duplicate codes.

## 16. Offline-first, idempotency and concurrency

- The host API is the only process that opens SQLite. Desktop clients call the API over loopback; LAN binding remains unavailable until TLS/device-trust review. Offline means no internet/cloud dependency, not independent terminal databases in the current single-PC architecture. Startup rejects non-loopback configured URLs and runtime non-loopback requests return `403 loopback_only`.
- Every mutating request runs in `SqliteTransactionManager.BeginImmediateAsync`; stock check, weighted-average math, sequence allocation, running balances, journal posting and document saves commit together or not at all.
- Optimistic concurrency: update/close commands include the client's `RowVersion`; mismatch returns 409 Conflict with ProblemDetails and does not overwrite. A retry must re-read the current row first. Financial posting validations that depend on balance use the immediate write lock, not stale client state.
- Retried posting requests are idempotent when the caller supplies `Idempotency-Key`: authenticated mutating `/api` requests are handled by `IdempotencyMiddleware`. `IdempotencyKeys` unique `(StoreId, Operation, IdempotencyKeyValue)` records the SHA-256 request hash (store/method/path/query/body), `InProgress` -> `Completed`/`Failed`, status code and response body (up to 16,000 characters) for 24 hours. Same key + same hash replays the stored completed response without re-posting; different hash returns 409 `idempotency_conflict`; in-progress/failed keys return 409; invalid keys return 400. Expiry and in-progress/failed collisions are covered by HTTP integration tests. Desktop `ApiClient` generates one key per logical mutating command, reuses it for transport retry attempts of that command, rotates to a new key for an explicit user command, omits keys on GETs, and maps timeout/unreachable errors for localized display (ADR-040).
- SQLite contention policy: the host uses the connection timeout (`Default Timeout=15`), short `BEGIN IMMEDIATE` transactions and `SqliteTransactionManager` bounded retry (up to 5 attempts with exponential backoff for SQLite busy/locked errors 5/6); an integration test holds an external write lock and verifies retry. Multi-terminal LAN stress validation remains pending. `SQLITE_BUSY` on foreign process/file sharing is not supported because the database must remain local to the host machine.
- No cloud sync runs in the initial milestone. `SyncQueue`, `SyncHistories` and `SyncConflicts` are dormant for a future PostgreSQL/cloud target; when activated, local timestamps/device ids/UUIDv7 ids support last-writer-wins only for non-financial masters, while financial conflicts must be explicit `SyncConflicts` records and never silently overwrite.

## 17. Localization and formatting

- Supported language codes start with `en` (LTR), `ur` (Urdu, RTL) and `sd` (Sindhi, RTL), seeded in `Languages`. All three are active by default; `LocalizedResources` holds store overrides and category/payment-method name translations, `ProductTranslations` holds localized product names/search keywords, `ReceiptTemplates` holds multilingual receipt layouts, and `PrintJobs` records the language used.
- Implemented desktop: all visible labels/messages resolve from embedded `en`/`ur`/`sd` JSON catalogs (776 keys each, key/placeholder parity and referenced-key validation) through `LocalizationService`/`LocalizedText`; hardcoded English placeholders are rejected by the localization test (shell brand mark `K`/`KiryanaPOS` remains a brand identifier). Server validation errors are returned as English ProblemDetails with machine `code`; the desktop maps known codes to localized `Error.*` messages. Product names display/search using active `ProductTranslations` (configured language codes, blank translation names delete on update) and fall back to `Product.Name`. Category and payment-method names are translated through existing `LocalizedResources` namespaces `CategoryName` and `PaymentMethodName` (key = entity GUID in `D` format, lowercase language code, active flag); bootstrap returns active translations for desktop display and Settings preloads existing translations when a lookup/language is selected; base names remain unchanged and translation edits write before/after audit JSON. Store-defined `LocalizedResources` rows are administered through `settings.manage`, loaded after sign-in for `auth.session`, and precedence is requested-language override -> requested catalog -> default-language override -> default catalog; inactive overrides are ignored. OFL Google Noto Nastaliq Urdu (`NotoNastaliqUrdu-Variable.ttf`) and Noto Naskh Arabic (`NotoNaskhArabic-Variable.ttf`) variable fonts are bundled/embedded for Urdu/Sindhi; manual shaping acceptance on target Windows machines/printers remains **[OPEN]**.
- Right-to-left layout mirrors the full UI when `Language.Direction = Rtl`; numbers remain Western digits (or a future locale choice), currency symbol is `Rs`/`PKR` with paisa stored as integer. Desktop money parsing/formatting uses integer-safe `Formatters`. `DateTimeOffset` is stored UTC but displayed in the store time zone; template/print jobs capture the selected language.
- Printing: `ReceiptTemplates` stores per-document-type/language HTML or JSON `{"body":"..."}` templates with `{{Placeholder}}` tokens and header/footer/paper-width overrides; `PrintService` renders sale/return/purchase/payment documents and persists a durable `PrintJob` containing the rendered payload, template/device links, language, copies, printer name, status, attempt count, last error and printed timestamp. Allowed status transitions are validated (`print_job_status_invalid`). Desktop sale checkout creates a durable job, writes the rendered payload for opening and marks it `Printing`; Settings manages templates/jobs. Physical print transport (Windows spooler/ESC-POS) and printer verification remain target-hardware acceptance items.

## 18. Validation and testing expectations for workflows

Integration tests in `tests/KiryanaPOS.IntegrationTests/WorkflowTests.cs` and existing unit/integration tests currently cover the implemented workflows and at minimum should continue to prove:

1. **Implemented/covered:** sale with mixed cash/card/advance/credit and payment-less customer sales, balanced journal, customer ledger/control tie-out, stock issue at weighted average, COGS, payment/cash rows, no negative stock.
2. **Implemented/covered:** rollback atomicity for insufficient drawer cash, duplicate invoice, validation failure and stock checks — no header, movement, ledger, journal, payment, cash row or consumed number on failure; numbering rollback/concurrency tests.
3. **Implemented/covered:** weighted-average receipt/issue/return sequence including zero-stock reset, free sample/opening stock, sale return restoring original cost, purchase return at current average with `4300` purchase price variance and cumulative stock rollback; transfer dispatch/receipt carrying cost is covered, while target-hardware verification remains release acceptance.
4. **Implemented/covered:** purchase journal with AP control and supplier subledger tie-out, supplier payment/advance cases, purchase-return journal and supplier payable/negative-advance behavior.
5. **Implemented/covered:** sale return partial quantities, restock vs non-restock, customer credit vs external refund, cumulative return limits, walk-in refund requirement, full sale reversal, and held-bill hold/resume/void lifecycle with no posting before checkout.
6. **Implemented/covered:** expense cash and non-cash, cash session open/close, expected cash math, cash session/availability enforcement (`insufficient_cash`, `cash_drawer_overdrawn`), cash over/short variance journal.
7. **Implemented/covered:** manual stock adjustments (increase/decrease/damage/expiry), physical stock count reconciliation with variance/gain/loss and journal posting, and inter-branch transfers through `1210` with branch-role validation, full/partial receipt, proportional cost allocation, batch reconciliation, draft/in-transit cancellation and duplicate-receipt rejection.
8. **Implemented/covered:** full sale reversal links returns/status; expense reversal, standalone payment reversal with document-linked rejection, supplier refunds and purchase-return reversal are covered; immutability triggers and direct SQL update/delete rejection are covered at schema level.
9. **Implemented/covered:** numbering rollback, concurrent terminals, period reset, prefix/padding formats, duplicate supplier invoice rejection (409/`supplier_invoice_duplicate`).
10. **Implemented/covered:** stale RowVersion concurrency mapped to conflict; HTTP idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision and SQLite busy-lock retry are covered.
11. **Implemented/covered:** every catalog key resolves in en/ur/sd with parity and referenced-key validation; template rendering/print-job payload and status transitions, batch/expiry FEFO flows, negotiated return credits, stock/slow-moving/expiry reports, scheduled/encrypted backup/retention with matching media archive restore, device registration/revocation, in-app notifications, product/category/payment-method translations, effective price types/product images, localized-resource overrides and precedence, transfer cancellation/partial receipt, POS override presentation logic, desktop retry-key behavior and SQLite busy-lock retry are covered. The deferred-batch integration suite additionally covers minimum-sale enforcement, store-wide credit limit/stock policy, automated low-stock Owner alerts with unread dedupe and expense alerts, explicit/header device attribution (including ignored invalid/stale headers), backdated sales/expenses requiring an existing open period and rejecting future dates, chronological statement running balances, historical EOD cash-session selection, finance account/period administration, and the 15 new consistency triggers rejecting direct SQL mutation/negative balances. Manual target-hardware UI/RTL/font shaping and physical printer output remain release acceptance.

## 19. Open business/accounting questions

The following must be answered by the product owner/accountant for production sign-off; the approved single-PC demo defaults are implemented and recorded in `DECISIONS.md`:

1. Final tax model for production: exclusive vs inclusive retail prices; default sales tax rate(s); purchase tax recoverable or capitalized; tax rounding per line vs invoice; further/withholding tax; tax registration details. **Approved demo default:** tax-exclusive with current configured product rates and non-recoverable/capitalized purchase tax.
2. Final production chart-of-accounts codes/names and whether Purchase Price Variance and Cash Over/Short are income or expense; treatment of cash session differences. **Approved demo default:** seeded `4300` and `5200` classification.
3. Purchase return valuation: working default uses original purchase cost/discount/tax with invoice-level discount allocated cumulatively to the final partial return; optional negotiated credits and supplier refunds are implemented with refund cap. Final production classification of `4300` variance needs accountant sign-off.
4. Return window/permission rules and restocking fee/restock decision permissions (discount/invoice-share pro-rata, batch-restocked and capped external-refund policy implemented). Remaining policy question is only whether a separate restocking-fee feature is desired.
5. Customer/supplier credit limits: per branch vs store-wide, whether limits apply to advances, and whether overrides are allowed. **Approved demo default:** store-wide customer credit limit enforcement.
6. Negative-advance refund policy; whether walk-in customers can receive account credit (currently forbidden without CustomerId); negative-stock authorization (approved demo default is no negative stock); backdated posting policy beyond the current open fiscal period (approved demo default is backdating only inside the existing current open period).
7. Included features scope: serial/IMEI tracking, promotions/price rules, loyalty points, weighing-scale integration and barcode label printing remain deferred. Batch/expiry FEFO tracking, held bills, adjustments/counts, transfers with cancellation and partial receipt, purchase returns and negotiated credits, product/category/payment-method names, images/translations/prices, statements/EOD, finance admin, notifications, localization overrides and bundled fonts are implemented and tested. **Approved demo default:** `Wholesale` is reference-only and minimum-sale override uses `sales.price.override`.
8. Receipt template schema evolution/versioning beyond current HTML/JSON `{"body":"..."}` and physical print transport (Windows spooler, ESC/POS network/USB) plus target-printer verification remain open acceptance items; durable template rendering/print-job workflow and printable HTML statements/EOD are implemented.
9. LAN TLS/binding, device trust enforcement, rate limiting, PIN login and future refresh-token rotation. Current local password/session, lockout, loopback guards, optional device attribution and Owner/Cashier permission behavior are documented in `SECURITY.md` and `PERMISSIONS.md`. Secure LAN mode is deferred unless explicitly approved.
10. Target-hardware restore drill, installer/service startup verification and LAN deployment policy; backup scheduling/retention/encryption with media archive restore, reversals and idempotency middleware are implemented and tested locally. Cloud sync/PostgreSQL remain deferred unless explicitly approved.
