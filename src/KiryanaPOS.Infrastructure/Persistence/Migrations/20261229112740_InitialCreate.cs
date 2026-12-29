using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace KiryanaPOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Languages",
                columns: table => new
                {
                    Code = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    NativeName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Languages", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Module = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Units",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Dimension = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Units", x => x.Id);
                    table.CheckConstraint("CK_Units_Dimension", "\"Dimension\" IN ('Count','Mass','Volume','Length','Other')");
                });

            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ParentAccountId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    AccountType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    NormalBalance = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    IsControlAccount = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsSystemAccount = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Accounts_Accounts_ParentAccountId",
                        column: x => x.ParentAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SettingKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    SettingValue = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    ValueType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: "String"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsEditable = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OccurredAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    CorrelationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    HttpMethod = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Path = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IpAddress = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: "Success"),
                    BeforeJson = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: true),
                    AfterJson = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: true),
                    Details = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BackupHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BackupType = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    RelativePath = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, defaultValue: ""),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    StartedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CompletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Error = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Branches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    AddressLine1 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AddressLine2 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    City = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Province = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    IsHeadOffice = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Brands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashRegisters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashRegisters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashRegisters_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CashRegisterId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OpenedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    OpeningFloatPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    ClosedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ClosedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ExpectedCashPaisa = table.Column<long>(type: "INTEGER", nullable: true),
                    CountedCashPaisa = table.Column<long>(type: "INTEGER", nullable: true),
                    DifferencePaisa = table.Column<long>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashSessions", x => x.Id);
                    table.CheckConstraint("CK_CashSessions_ClosedState", "(\"Status\" = 'Open' AND \"ClosedAtUtc\" IS NULL AND \"ClosedByUserId\" IS NULL AND \"ExpectedCashPaisa\" IS NULL AND \"CountedCashPaisa\" IS NULL AND \"DifferencePaisa\" IS NULL) OR (\"Status\" = 'Closed' AND \"ClosedAtUtc\" IS NOT NULL AND \"ClosedByUserId\" IS NOT NULL AND \"ExpectedCashPaisa\" IS NOT NULL AND \"CountedCashPaisa\" IS NOT NULL AND \"DifferencePaisa\" IS NOT NULL)");
                    table.CheckConstraint("CK_CashSessions_DifferenceFormula", "\"DifferencePaisa\" IS NULL OR \"DifferencePaisa\" = \"CountedCashPaisa\" - \"ExpectedCashPaisa\"");
                    table.CheckConstraint("CK_CashSessions_NonNegativeAmounts", "(\"ExpectedCashPaisa\" IS NULL OR \"ExpectedCashPaisa\" >= 0) AND (\"CountedCashPaisa\" IS NULL OR \"CountedCashPaisa\" >= 0)");
                    table.CheckConstraint("CK_CashSessions_OpeningFloatNonNegative", "\"OpeningFloatPaisa\" >= 0");
                    table.ForeignKey(
                        name: "FK_CashSessions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashSessions_CashRegisters_CashRegisterId",
                        column: x => x.CashRegisterId,
                        principalTable: "CashRegisters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CashRegisterId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TransactionType = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    AmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    OccurredAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    SourceDocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    SourceDocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SourceDocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    PaymentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExpenseId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    ReversalOfCashTransactionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashTransactions", x => x.Id);
                    table.CheckConstraint("CK_CashTransactions_AmountPositive", "\"AmountPaisa\" > 0");
                    table.ForeignKey(
                        name: "FK_CashTransactions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashTransactions_CashRegisters_CashRegisterId",
                        column: x => x.CashRegisterId,
                        principalTable: "CashRegisters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashTransactions_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashTransactions_CashTransactions_ReversalOfCashTransactionId",
                        column: x => x.ReversalOfCashTransactionId,
                        principalTable: "CashTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ParentCategoryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Categories_Categories_ParentCategoryId",
                        column: x => x.ParentCategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerLedgerEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EntryDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    EntryType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    DebitPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    BalanceAfterPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    DocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    DocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    PaymentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    JournalEntryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    ReversalOfEntryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerLedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_CustomerLedgerEntries_SingleDirection", "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))");
                    table.ForeignKey(
                        name: "FK_CustomerLedgerEntries_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerLedgerEntries_CustomerLedgerEntries_ReversalOfEntryId",
                        column: x => x.ReversalOfEntryId,
                        principalTable: "CustomerLedgerEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    FatherName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    AlternatePhone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Cnic = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    AddressLine1 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AddressLine2 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    City = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Area = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CreditLimitPaisa = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    BalancePaisa = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.Id);
                    table.CheckConstraint("CK_Customers_CreditLimitNonNegative", "\"CreditLimitPaisa\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "DeviceRegistrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    DeviceType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    OperatingSystem = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    MachineFingerprintHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    AppVersion = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    RegisteredAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    RegisteredByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    LastSeenAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    IsTrusted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    RevokedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceRegistrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceRegistrations_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseCategories_Accounts_ExpenseAccountId",
                        column: x => x.ExpenseAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Expenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ExpenseCategoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExpenseDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    PayeeName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    AmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ReversalOfExpenseId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Expenses", x => x.Id);
                    table.CheckConstraint("CK_Expenses_AmountPositive", "\"AmountPaisa\" > 0");
                    table.ForeignKey(
                        name: "FK_Expenses_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_ExpenseCategories_ExpenseCategoryId",
                        column: x => x.ExpenseCategoryId,
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_Expenses_ReversalOfExpenseId",
                        column: x => x.ReversalOfExpenseId,
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FiscalPeriods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClosedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FiscalPeriods", x => x.Id);
                    table.CheckConstraint("CK_FiscalPeriods_ClosedState", "(\"Status\" = 'Open' AND \"ClosedAtUtc\" IS NULL) OR (\"Status\" = 'Closed' AND \"ClosedAtUtc\" IS NOT NULL)");
                    table.CheckConstraint("CK_FiscalPeriods_DateRange", "\"EndDate\" >= \"StartDate\"");
                });

            migrationBuilder.CreateTable(
                name: "HeldSaleItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    HeldSaleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitPricePaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    DiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HeldSaleItems", x => x.Id);
                    table.CheckConstraint("CK_HeldSaleItems_NonNegativeAmounts", "\"UnitPricePaisa\" >= 0 AND \"DiscountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0");
                    table.CheckConstraint("CK_HeldSaleItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "HeldSales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    HoldNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    HeldByUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    HeldAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    SubtotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    DiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrandTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HeldSales", x => x.Id);
                    table.CheckConstraint("CK_HeldSales_AmountsNonNegative", "\"SubtotalPaisa\" >= 0 AND \"DiscountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0");
                    table.ForeignKey(
                        name: "FK_HeldSales_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HeldSales_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HeldSales_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HeldSales_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyKeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IdempotencyKeyValue = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Operation = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    RequestHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ResourceType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ResourceId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ResponseStatusCode = table.Column<int>(type: "INTEGER", nullable: true),
                    ResponseBody = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CompletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyKeys", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JournalEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FiscalPeriodId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    EntryDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    PostingDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    SourceDocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SourceDocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SourceDocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ReversalOfJournalEntryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    TotalDebitPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalCreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CurrencyCode = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false, defaultValue: "PKR"),
                    PostedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    PostedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalEntries", x => x.Id);
                    table.CheckConstraint("CK_JournalEntries_Balanced", "\"TotalDebitPaisa\" = \"TotalCreditPaisa\" AND \"TotalDebitPaisa\" > 0");
                    table.ForeignKey(
                        name: "FK_JournalEntries_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalEntries_FiscalPeriods_FiscalPeriodId",
                        column: x => x.FiscalPeriodId,
                        principalTable: "FiscalPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalEntries_JournalEntries_ReversalOfJournalEntryId",
                        column: x => x.ReversalOfJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JournalLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    AccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DebitPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalLines", x => x.Id);
                    table.CheckConstraint("CK_JournalLines_SingleDirection", "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))");
                    table.ForeignKey(
                        name: "FK_JournalLines_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalLines_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalLines_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LocalizedResources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LanguageCode = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    ResourceNamespace = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ResourceKey = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalizedResources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LocalizedResources_Languages_LanguageCode",
                        column: x => x.LanguageCode,
                        principalTable: "Languages",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Channel = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    TemplateCode = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Recipient = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Body = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    RelatedDocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    RelatedDocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Error = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    SentAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ReadAtUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationLogs_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NumberSequences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SeriesCode = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: "DEFAULT"),
                    PeriodKey = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: ""),
                    Prefix = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: ""),
                    NextNumber = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    PaddingLength = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 6),
                    ResetPolicy = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NumberSequences", x => x.Id);
                    table.CheckConstraint("CK_NumberSequences_NextNumberPositive", "\"NextNumber\" >= 1");
                    table.CheckConstraint("CK_NumberSequences_PaddingRange", "\"PaddingLength\" BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_NumberSequences_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentMethods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    AccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IsCashDrawer = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    RequiresReference = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsSystemMethod = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentMethods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentMethods_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Purpose = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    PaymentMethodId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TenderedAmountPaisa = table.Column<long>(type: "INTEGER", nullable: true),
                    PaidAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SaleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SaleReturnId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PurchaseId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PurchaseReturnId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ReversalOfPaymentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint("CK_Payments_AmountPositive", "\"AmountPaisa\" > 0");
                    table.CheckConstraint("CK_Payments_PurposeDirection", "(\"Purpose\" IN ('SaleReceipt','CustomerReceipt','SupplierRefund') AND \"Direction\" = 'MoneyIn') OR (\"Purpose\" IN ('SaleRefund','CustomerRefund','SupplierPayment') AND \"Direction\" = 'MoneyOut')");
                    table.CheckConstraint("CK_Payments_TenderedAtLeastAmount", "\"TenderedAmountPaisa\" IS NULL OR \"TenderedAmountPaisa\" >= \"AmountPaisa\"");
                    table.ForeignKey(
                        name: "FK_Payments_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_PaymentMethods_PaymentMethodId",
                        column: x => x.PaymentMethodId,
                        principalTable: "PaymentMethods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Payments_ReversalOfPaymentId",
                        column: x => x.ReversalOfPaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrintJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReceiptTemplateId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    DocumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumberSnapshot = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    LanguageCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    PrinterName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    Copies = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 1),
                    Payload = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    PrintedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrintJobs", x => x.Id);
                    table.CheckConstraint("CK_PrintJobs_CopiesRange", "\"Copies\" BETWEEN 1 AND 10");
                    table.ForeignKey(
                        name: "FK_PrintJobs_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrintJobs_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrintJobs_Languages_LanguageCode",
                        column: x => x.LanguageCode,
                        principalTable: "Languages",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductBarcodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Barcode = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    BarcodeType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBarcodes", x => x.Id);
                    table.CheckConstraint("CK_ProductBarcodes_BarcodeNotEmpty", "length(\"Barcode\") > 0");
                });

            migrationBuilder.CreateTable(
                name: "ProductBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BatchNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ManufacturingDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    ReceivedQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    RemainingQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBatches", x => x.Id);
                    table.CheckConstraint("CK_ProductBatches_ExpiryRange", "\"ManufacturingDate\" IS NULL OR \"ExpiryDate\" IS NULL OR \"ExpiryDate\" >= \"ManufacturingDate\"");
                    table.CheckConstraint("CK_ProductBatches_NonNegativeQuantities", "\"ReceivedQuantityMilli\" >= 0 AND \"RemainingQuantityMilli\" >= 0");
                    table.ForeignKey(
                        name: "FK_ProductBatches_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductImages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RelativePath = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ByteSize = table.Column<long>(type: "INTEGER", nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    AltText = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductImages", x => x.Id);
                    table.CheckConstraint("CK_ProductImages_ByteSizePositive", "\"ByteSize\" > 0");
                    table.CheckConstraint("CK_ProductImages_Sha256Length", "length(\"Sha256\") = 64");
                });

            migrationBuilder.CreateTable(
                name: "ProductPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PriceType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    AmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    EffectiveFromUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    EffectiveToUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPrices", x => x.Id);
                    table.CheckConstraint("CK_ProductPrices_AmountNonNegative", "\"AmountPaisa\" >= 0");
                    table.CheckConstraint("CK_ProductPrices_EffectiveRange", "\"EffectiveToUtc\" IS NULL OR \"EffectiveToUtc\" > \"EffectiveFromUtc\"");
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CategoryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BrandId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BaseUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Sku = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    IsStockTracked = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    IsBatchTracked = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsExpiryTracked = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_ExpiryNeedsBatch", "\"IsExpiryTracked\" = 0 OR \"IsBatchTracked\" = 1");
                    table.CheckConstraint("CK_Products_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_Products_Brands_BrandId",
                        column: x => x.BrandId,
                        principalTable: "Brands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Products_Units_BaseUnitId",
                        column: x => x.BaseUnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockBalances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    AverageCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    ReorderLevelMilli = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockBalances", x => x.Id);
                    table.CheckConstraint("CK_StockBalances_NonNegative", "\"QuantityMilli\" >= 0 AND \"ReorderLevelMilli\" >= 0 AND \"AverageCostMicroPaisa\" >= 0");
                    table.ForeignKey(
                        name: "FK_StockBalances_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockBalances_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductTranslations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LanguageCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ShortName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Keywords = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductTranslations_Languages_LanguageCode",
                        column: x => x.LanguageCode,
                        principalTable: "Languages",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductTranslations_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductUnits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConversionNumerator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    ConversionDenominator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    IsBaseUnit = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsDefaultSaleUnit = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsDefaultPurchaseUnit = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductUnits", x => x.Id);
                    table.CheckConstraint("CK_ProductUnits_Denominator", "\"ConversionDenominator\" > 0");
                    table.CheckConstraint("CK_ProductUnits_Numerator", "\"ConversionNumerator\" > 0");
                    table.ForeignKey(
                        name: "FK_ProductUnits_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductUnits_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PurchaseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ConversionNumerator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    ConversionDenominator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrossCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    NetCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseUnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseItems", x => x.Id);
                    table.CheckConstraint("CK_PurchaseItems_AmountsNonNegative", "\"UnitCostPaisa\" >= 0 AND \"GrossCostPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetCostPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"BaseUnitCostMicroPaisa\" >= 0");
                    table.CheckConstraint("CK_PurchaseItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetCostPaisa\" + \"TaxPaisa\"");
                    table.CheckConstraint("CK_PurchaseItems_NetFormula", "\"NetCostPaisa\" = \"GrossCostPaisa\" - \"LineDiscountPaisa\"");
                    table.CheckConstraint("CK_PurchaseItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0 AND \"ConversionNumerator\" > 0 AND \"ConversionDenominator\" > 0");
                    table.CheckConstraint("CK_PurchaseItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_PurchaseItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseItems_ProductUnits_ProductUnitId",
                        column: x => x.ProductUnitId,
                        principalTable: "ProductUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturnItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PurchaseReturnId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    PurchaseItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrossCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    NetCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InventoryUnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InventoryValueRemovedPaisa = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturnItems", x => x.Id);
                    table.CheckConstraint("CK_PurchaseReturnItems_AmountsNonNegative", "\"UnitCostPaisa\" >= 0 AND \"GrossCostPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetCostPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"InventoryUnitCostMicroPaisa\" >= 0 AND \"InventoryValueRemovedPaisa\" >= 0");
                    table.CheckConstraint("CK_PurchaseReturnItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetCostPaisa\" + \"TaxPaisa\"");
                    table.CheckConstraint("CK_PurchaseReturnItems_NetFormula", "\"NetCostPaisa\" = \"GrossCostPaisa\" - \"LineDiscountPaisa\"");
                    table.CheckConstraint("CK_PurchaseReturnItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                    table.CheckConstraint("CK_PurchaseReturnItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_ProductUnits_ProductUnitId",
                        column: x => x.ProductUnitId,
                        principalTable: "ProductUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_PurchaseItems_PurchaseItemId",
                        column: x => x.PurchaseItemId,
                        principalTable: "PurchaseItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    OriginalPurchaseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProcessedByUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ReturnDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    SubtotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrandTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    RefundReceivedPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InventoryValueRemovedPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    PurchasePriceVariancePaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ReversalOfPurchaseReturnId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturns", x => x.Id);
                    table.CheckConstraint("CK_PurchaseReturns_GrandTotalFormula", "\"GrandTotalPaisa\" = \"SubtotalPaisa\" + \"TaxTotalPaisa\"");
                    table.CheckConstraint("CK_PurchaseReturns_NonNegativeAmounts", "\"SubtotalPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"RefundReceivedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"InventoryValueRemovedPaisa\" >= 0");
                    table.CheckConstraint("CK_PurchaseReturns_PriceVarianceFormula", "\"PurchasePriceVariancePaisa\" = \"GrandTotalPaisa\" - \"InventoryValueRemovedPaisa\"");
                    table.CheckConstraint("CK_PurchaseReturns_SettlementFormula", "\"GrandTotalPaisa\" = \"RefundReceivedPaisa\" + \"CreditPaisa\"");
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_PurchaseReturns_ReversalOfPurchaseReturnId",
                        column: x => x.ReversalOfPurchaseReturnId,
                        principalTable: "PurchaseReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Purchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SupplierInvoiceNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    PurchaseDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ReceivedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    GrossTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InvoiceDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrandTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    PaidTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    AdvanceAppliedPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Purchases", x => x.Id);
                    table.CheckConstraint("CK_Purchases_AmountsNonNegative", "\"GrossTotalPaisa\" >= 0 AND \"LineDiscountTotalPaisa\" >= 0 AND \"InvoiceDiscountPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"PaidTotalPaisa\" >= 0 AND \"AdvanceAppliedPaisa\" >= 0 AND \"CreditPaisa\" >= 0");
                    table.CheckConstraint("CK_Purchases_GrandTotalFormula", "\"GrandTotalPaisa\" = \"GrossTotalPaisa\" - \"LineDiscountTotalPaisa\" - \"InvoiceDiscountPaisa\" + \"TaxTotalPaisa\"");
                    table.CheckConstraint("CK_Purchases_SettlementFormula", "\"GrandTotalPaisa\" = \"PaidTotalPaisa\" + \"AdvanceAppliedPaisa\" + \"CreditPaisa\"");
                    table.ForeignKey(
                        name: "FK_Purchases_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReceiptTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    DocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    LanguageCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    PaperWidthMm = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 80),
                    TemplateBody = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: false, defaultValue: "{}"),
                    HeaderText = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    FooterText = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReceiptTemplates", x => x.Id);
                    table.CheckConstraint("CK_ReceiptTemplates_PaperWidthMm", "\"PaperWidthMm\" IN (58, 80)");
                    table.ForeignKey(
                        name: "FK_ReceiptTemplates_Languages_LanguageCode",
                        column: x => x.LanguageCode,
                        principalTable: "Languages",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PermissionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GrantedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    GrantedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    IsSystemRole = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SaleItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SaleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    BarcodeSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ConversionNumerator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    ConversionDenominator = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitPricePaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrossAmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    NetAmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CostOfGoodsSoldPaisa = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleItems", x => x.Id);
                    table.CheckConstraint("CK_SaleItems_AmountsNonNegative", "\"UnitPricePaisa\" >= 0 AND \"GrossAmountPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetAmountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"UnitCostMicroPaisa\" >= 0 AND \"CostOfGoodsSoldPaisa\" >= 0");
                    table.CheckConstraint("CK_SaleItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetAmountPaisa\" + \"TaxPaisa\"");
                    table.CheckConstraint("CK_SaleItems_NetFormula", "\"NetAmountPaisa\" = \"GrossAmountPaisa\" - \"LineDiscountPaisa\"");
                    table.CheckConstraint("CK_SaleItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0 AND \"ConversionNumerator\" > 0 AND \"ConversionDenominator\" > 0");
                    table.CheckConstraint("CK_SaleItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_SaleItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleItems_ProductUnits_ProductUnitId",
                        column: x => x.ProductUnitId,
                        principalTable: "ProductUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleReturnItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SaleReturnId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LineNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    SaleItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductUnitId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProductNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UnitNameSnapshot = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    BaseQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitPricePaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrossAmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    NetAmountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxRateBasisPoints = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    RestockInventory = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InventoryCostRestoredPaisa = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleReturnItems", x => x.Id);
                    table.CheckConstraint("CK_SaleReturnItems_AmountsNonNegative", "\"UnitPricePaisa\" >= 0 AND \"GrossAmountPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetAmountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"UnitCostMicroPaisa\" >= 0 AND \"InventoryCostRestoredPaisa\" >= 0");
                    table.CheckConstraint("CK_SaleReturnItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetAmountPaisa\" + \"TaxPaisa\"");
                    table.CheckConstraint("CK_SaleReturnItems_NetFormula", "\"NetAmountPaisa\" = \"GrossAmountPaisa\" - \"LineDiscountPaisa\"");
                    table.CheckConstraint("CK_SaleReturnItems_NoCostIfNotRestocked", "\"RestockInventory\" = 1 OR \"InventoryCostRestoredPaisa\" = 0");
                    table.CheckConstraint("CK_SaleReturnItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                    table.CheckConstraint("CK_SaleReturnItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                    table.ForeignKey(
                        name: "FK_SaleReturnItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturnItems_ProductUnits_ProductUnitId",
                        column: x => x.ProductUnitId,
                        principalTable: "ProductUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturnItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturnItems_SaleItems_SaleItemId",
                        column: x => x.SaleItemId,
                        principalTable: "SaleItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    OriginalSaleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ProcessedByUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ReturnDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    SubtotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrandTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    RefundedPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InventoryCostRestoredPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ReversalOfSaleReturnId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleReturns", x => x.Id);
                    table.CheckConstraint("CK_SaleReturns_AmountsNonNegative", "\"SubtotalPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"RefundedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"InventoryCostRestoredPaisa\" >= 0");
                    table.CheckConstraint("CK_SaleReturns_CreditRequiresCustomer", "\"CreditPaisa\" = 0 OR \"CustomerId\" IS NOT NULL");
                    table.CheckConstraint("CK_SaleReturns_GrandTotalFormula", "\"GrandTotalPaisa\" = \"SubtotalPaisa\" + \"TaxTotalPaisa\"");
                    table.CheckConstraint("CK_SaleReturns_SettlementFormula", "\"GrandTotalPaisa\" = \"RefundedPaisa\" + \"CreditPaisa\"");
                    table.ForeignKey(
                        name: "FK_SaleReturns_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturns_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturns_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturns_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleReturns_SaleReturns_ReversalOfSaleReturnId",
                        column: x => x.ReversalOfSaleReturnId,
                        principalTable: "SaleReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CashSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SoldByUserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SaleDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    SubtotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    LineDiscountTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    InvoiceDiscountPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TaxTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    GrandTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    PaidTotalPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    AdvanceAppliedPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    ChangePaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CostOfGoodsSoldPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sales", x => x.Id);
                    table.CheckConstraint("CK_Sales_AmountsNonNegative", "\"SubtotalPaisa\" >= 0 AND \"LineDiscountTotalPaisa\" >= 0 AND \"InvoiceDiscountPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"PaidTotalPaisa\" >= 0 AND \"AdvanceAppliedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"ChangePaisa\" >= 0 AND \"CostOfGoodsSoldPaisa\" >= 0");
                    table.CheckConstraint("CK_Sales_CreditRequiresCustomer", "\"CreditPaisa\" = 0 OR \"CustomerId\" IS NOT NULL");
                    table.CheckConstraint("CK_Sales_GrandTotalFormula", "\"GrandTotalPaisa\" = \"SubtotalPaisa\" - \"LineDiscountTotalPaisa\" - \"InvoiceDiscountPaisa\" + \"TaxTotalPaisa\"");
                    table.CheckConstraint("CK_Sales_SettlementFormula", "\"GrandTotalPaisa\" = \"PaidTotalPaisa\" + \"AdvanceAppliedPaisa\" + \"CreditPaisa\"");
                    table.ForeignKey(
                        name: "FK_Sales_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Sales_CashSessions_CashSessionId",
                        column: x => x.CashSessionId,
                        principalTable: "CashSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Sales_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Sales_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockAdjustmentItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StockAdjustmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAdjustmentItems", x => x.Id);
                    table.CheckConstraint("CK_StockAdjustmentItems_CostNonNegative", "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0");
                    table.CheckConstraint("CK_StockAdjustmentItems_QuantityPositive", "\"QuantityMilli\" > 0");
                    table.ForeignKey(
                        name: "FK_StockAdjustmentItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustmentItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    AdjustmentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AdjustmentDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    PostedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    PostedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReversalOfAdjustmentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockAdjustments_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustments_StockAdjustments_ReversalOfAdjustmentId",
                        column: x => x.ReversalOfAdjustmentId,
                        principalTable: "StockAdjustments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockCountItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StockCountId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SystemQuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    CountedQuantityMilli = table.Column<long>(type: "INTEGER", nullable: true),
                    VarianceQuantityMilli = table.Column<long>(type: "INTEGER", nullable: true),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    CountedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    CountedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCountItems", x => x.Id);
                    table.CheckConstraint("CK_StockCountItems_NonNegative", "\"SystemQuantityMilli\" >= 0 AND (\"CountedQuantityMilli\" IS NULL OR \"CountedQuantityMilli\" >= 0) AND \"UnitCostMicroPaisa\" >= 0");
                    table.ForeignKey(
                        name: "FK_StockCountItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockCountItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockCounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    CountDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    PostedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    PostedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    StockAdjustmentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockCounts_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockCounts_StockAdjustments_StockAdjustmentId",
                        column: x => x.StockAdjustmentId,
                        principalTable: "StockAdjustments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MovementType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    QuantityInMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    QuantityOutMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    BalanceAfterMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    SourceDocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SourceDocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SourceDocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    SourceLineId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OccurredAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReversalOfMovementId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMovements", x => x.Id);
                    table.CheckConstraint("CK_StockMovements_NonNegative", "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0 AND \"BalanceAfterMilli\" >= 0");
                    table.CheckConstraint("CK_StockMovements_SingleDirection", "((\"QuantityInMilli\" > 0 AND \"QuantityOutMilli\" = 0) OR (\"QuantityInMilli\" = 0 AND \"QuantityOutMilli\" > 0))");
                    table.ForeignKey(
                        name: "FK_StockMovements_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_StockMovements_ReversalOfMovementId",
                        column: x => x.ReversalOfMovementId,
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransferItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StockTransferId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    QuantityMilli = table.Column<long>(type: "INTEGER", nullable: false),
                    UnitCostMicroPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalCostPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransferItems", x => x.Id);
                    table.CheckConstraint("CK_StockTransferItems_CostNonNegative", "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0");
                    table.CheckConstraint("CK_StockTransferItems_QuantityPositive", "\"QuantityMilli\" > 0");
                    table.ForeignKey(
                        name: "FK_StockTransferItems_ProductBatches_ProductBatchId",
                        column: x => x.ProductBatchId,
                        principalTable: "ProductBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    FromBranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ToBranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TransferDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    DispatchedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DispatchedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReceivedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ReceivedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransfers", x => x.Id);
                    table.CheckConstraint("CK_StockTransfers_DifferentBranches", "\"FromBranchId\" <> \"ToBranchId\"");
                    table.ForeignKey(
                        name: "FK_StockTransfers_Branches_FromBranchId",
                        column: x => x.FromBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_Branches_ToBranchId",
                        column: x => x.ToBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Stores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    LegalName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Ntn = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Strn = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AddressLine1 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AddressLine2 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    City = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Province = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CurrencyCode = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false, defaultValue: "PKR"),
                    TimeZoneId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, defaultValue: "Asia/Karachi"),
                    DefaultLanguageCode = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false, defaultValue: "en"),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Stores_Languages_DefaultLanguageCode",
                        column: x => x.DefaultLanguageCode,
                        principalTable: "Languages",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SyncHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    StartedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CompletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    RecordsProcessed = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    ConflictCount = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    CheckpointToken = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    Error = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncHistories", x => x.Id);
                    table.CheckConstraint("CK_SyncHistory_NonNegative", "\"RecordsProcessed\" >= 0 AND \"ConflictCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_SyncHistories_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SyncHistories_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SyncQueue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    EntityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Operation = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: true),
                    PayloadHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    OccurredAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    NextAttemptAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    SyncedAtUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncQueue", x => x.Id);
                    table.CheckConstraint("CK_SyncQueue_NonNegative", "\"AttemptCount\" >= 0 AND \"Version\" >= 1");
                    table.ForeignKey(
                        name: "FK_SyncQueue_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SyncQueue_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SyncQueue_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    HomeBranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    FullName = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    PasswordHash = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    PinHash = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    SecurityStamp = table.Column<Guid>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    IsLocked = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    FailedAccessCount = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    LockoutEndUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    LastLoginAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    MustChangePassword = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Branches_HomeBranchId",
                        column: x => x.HomeBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Users_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Users_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Users_Users_DeletedByUserId",
                        column: x => x.DeletedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Users_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    ContactPerson = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    AlternatePhone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Ntn = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    AddressLine1 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AddressLine2 = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    City = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CreditLimitPaisa = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    BalancePaisa = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 0L),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UpdatedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                    table.CheckConstraint("CK_Suppliers_CreditLimitNonNegative", "\"CreditLimitPaisa\" >= 0");
                    table.ForeignKey(
                        name: "FK_Suppliers_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Suppliers_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Suppliers_Users_DeletedByUserId",
                        column: x => x.DeletedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Suppliers_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SyncConflicts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    EntityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LocalVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    RemoteVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    LocalPayloadJson = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: false),
                    RemotePayloadJson = table.Column<string>(type: "TEXT", maxLength: 16000, nullable: false),
                    ConflictType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Resolution = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ResolvedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ResolvedByUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncConflicts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SyncConflicts_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SyncConflicts_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AssignedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DeviceRegistrationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RefreshTokenHash = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    TokenFamilyId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IssuedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    LastUsedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    RevokedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    RevokedReason = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    IpAddress = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    UserAgent = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    RowVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSessions", x => x.Id);
                    table.CheckConstraint("CK_UserSessions_Expiry", "\"ExpiresAtUtc\" > \"IssuedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_UserSessions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserSessions_DeviceRegistrations_DeviceRegistrationId",
                        column: x => x.DeviceRegistrationId,
                        principalTable: "DeviceRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserSessions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierLedgerEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StoreId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EntryDateUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    EntryType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    DebitPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    CreditPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    BalanceAfterPaisa = table.Column<long>(type: "INTEGER", nullable: false),
                    DocumentType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    DocumentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DocumentNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    PaymentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    JournalEntryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    ReversalOfEntryId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierLedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_SupplierLedgerEntries_SingleDirection", "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))");
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_SupplierLedgerEntries_ReversalOfEntryId",
                        column: x => x.ReversalOfEntryId,
                        principalTable: "SupplierLedgerEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierLedgerEntries_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Languages",
                columns: new[] { "Code", "Direction", "IsActive", "Name", "NativeName", "SortOrder" },
                values: new object[,]
                {
                    { "en", "Ltr", true, "English", "English", 1 },
                    { "sd", "Rtl", true, "Sindhi", "سنڌي", 3 },
                    { "ur", "Rtl", true, "Urdu", "اردو", 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_CreatedByUserId",
                table: "Accounts",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_DeletedByUserId",
                table: "Accounts",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_ParentAccountId",
                table: "Accounts",
                column: "ParentAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_StoreId_AccountType",
                table: "Accounts",
                columns: new[] { "StoreId", "AccountType" });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_StoreId_Code",
                table: "Accounts",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_StoreId_ParentAccountId",
                table: "Accounts",
                columns: new[] { "StoreId", "ParentAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_UpdatedByUserId",
                table: "Accounts",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSettings_BranchId",
                table: "AppSettings",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSettings_CreatedByUserId",
                table: "AppSettings",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSettings_UpdatedByUserId",
                table: "AppSettings",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_AppSettings_BranchKey",
                table: "AppSettings",
                columns: new[] { "StoreId", "BranchId", "SettingKey" },
                unique: true,
                filter: "\"BranchId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_AppSettings_StoreKey",
                table: "AppSettings",
                columns: new[] { "StoreId", "SettingKey" },
                unique: true,
                filter: "\"BranchId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_BranchId",
                table: "AuditLogs",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CorrelationId",
                table: "AuditLogs",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_DeviceRegistrationId",
                table: "AuditLogs",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_StoreId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "StoreId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "UserId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_CreatedByUserId",
                table: "BackupHistories",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_Status",
                table: "BackupHistories",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_StoreId_StartedAtUtc",
                table: "BackupHistories",
                columns: new[] { "StoreId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CreatedByUserId",
                table: "Branches",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_DeletedByUserId",
                table: "Branches",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_StoreId_Code",
                table: "Branches",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Branches_StoreId_IsActive",
                table: "Branches",
                columns: new[] { "StoreId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Branches_UpdatedByUserId",
                table: "Branches",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Branches_OneHeadOfficePerStore",
                table: "Branches",
                column: "StoreId",
                unique: true,
                filter: "\"IsHeadOffice\" = 1 AND \"IsDeleted\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_CreatedByUserId",
                table: "Brands",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_DeletedByUserId",
                table: "Brands",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_StoreId_Code",
                table: "Brands",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Brands_StoreId_Name",
                table: "Brands",
                columns: new[] { "StoreId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Brands_UpdatedByUserId",
                table: "Brands",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_BranchId_Code",
                table: "CashRegisters",
                columns: new[] { "BranchId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_CreatedByUserId",
                table: "CashRegisters",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_DeletedByUserId",
                table: "CashRegisters",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_DeviceRegistrationId",
                table: "CashRegisters",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_StoreId",
                table: "CashRegisters",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisters_UpdatedByUserId",
                table: "CashRegisters",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_BranchId_DocumentNumber",
                table: "CashSessions",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_BranchId_Status",
                table: "CashSessions",
                columns: new[] { "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_ClosedByUserId",
                table: "CashSessions",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_CreatedByUserId",
                table: "CashSessions",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_OpenedByUserId_OpenedAtUtc",
                table: "CashSessions",
                columns: new[] { "OpenedByUserId", "OpenedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_StoreId",
                table: "CashSessions",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_CashSessions_UpdatedByUserId",
                table: "CashSessions",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CashSessions_OneOpenSessionPerRegister",
                table: "CashSessions",
                column: "CashRegisterId",
                unique: true,
                filter: "\"Status\" = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_BranchId",
                table: "CashTransactions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_CashRegisterId_OccurredAtUtc",
                table: "CashTransactions",
                columns: new[] { "CashRegisterId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_CashSessionId_OccurredAtUtc",
                table: "CashTransactions",
                columns: new[] { "CashSessionId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_CreatedByUserId",
                table: "CashTransactions",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_ExpenseId",
                table: "CashTransactions",
                column: "ExpenseId");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_PaymentId",
                table: "CashTransactions",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_SourceDocumentType_SourceDocumentId",
                table: "CashTransactions",
                columns: new[] { "SourceDocumentType", "SourceDocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_StoreId",
                table: "CashTransactions",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "UX_CashTransactions_ReversalOfCashTransactionId",
                table: "CashTransactions",
                column: "ReversalOfCashTransactionId",
                unique: true,
                filter: "\"ReversalOfCashTransactionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_CreatedByUserId",
                table: "Categories",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_DeletedByUserId",
                table: "Categories",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_ParentCategoryId",
                table: "Categories",
                column: "ParentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_StoreId_Code",
                table: "Categories",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_StoreId_Name",
                table: "Categories",
                columns: new[] { "StoreId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_StoreId_ParentCategoryId",
                table: "Categories",
                columns: new[] { "StoreId", "ParentCategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_UpdatedByUserId",
                table: "Categories",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_BranchId",
                table: "CustomerLedgerEntries",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_CreatedByUserId",
                table: "CustomerLedgerEntries",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_CustomerId_EntryDateUtc",
                table: "CustomerLedgerEntries",
                columns: new[] { "CustomerId", "EntryDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_CustomerId_Id",
                table: "CustomerLedgerEntries",
                columns: new[] { "CustomerId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_DocumentType_DocumentId",
                table: "CustomerLedgerEntries",
                columns: new[] { "DocumentType", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_JournalEntryId",
                table: "CustomerLedgerEntries",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_PaymentId",
                table: "CustomerLedgerEntries",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_StoreId_EntryDateUtc",
                table: "CustomerLedgerEntries",
                columns: new[] { "StoreId", "EntryDateUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CustomerLedgerEntries_ReversalOfEntryId",
                table: "CustomerLedgerEntries",
                column: "ReversalOfEntryId",
                unique: true,
                filter: "\"ReversalOfEntryId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CreatedByUserId",
                table: "Customers",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_DeletedByUserId",
                table: "Customers",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_StoreId_Code",
                table: "Customers",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_StoreId_IsActive_IsDeleted",
                table: "Customers",
                columns: new[] { "StoreId", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_StoreId_Name",
                table: "Customers",
                columns: new[] { "StoreId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_StoreId_Phone",
                table: "Customers",
                columns: new[] { "StoreId", "Phone" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_UpdatedByUserId",
                table: "Customers",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_BranchId",
                table: "DeviceRegistrations",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_CreatedByUserId",
                table: "DeviceRegistrations",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_RegisteredByUserId",
                table: "DeviceRegistrations",
                column: "RegisteredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_StoreId_BranchId",
                table: "DeviceRegistrations",
                columns: new[] { "StoreId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_StoreId_DeviceCode",
                table: "DeviceRegistrations",
                columns: new[] { "StoreId", "DeviceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_UpdatedByUserId",
                table: "DeviceRegistrations",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_DeviceRegistrations_ActiveFingerprint",
                table: "DeviceRegistrations",
                column: "MachineFingerprintHash",
                unique: true,
                filter: "\"IsActive\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_CreatedByUserId",
                table: "ExpenseCategories",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_DeletedByUserId",
                table: "ExpenseCategories",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_ExpenseAccountId",
                table: "ExpenseCategories",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_StoreId_Code",
                table: "ExpenseCategories",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_UpdatedByUserId",
                table: "ExpenseCategories",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_BranchId_DocumentNumber",
                table: "Expenses",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_BranchId_ExpenseDateUtc",
                table: "Expenses",
                columns: new[] { "BranchId", "ExpenseDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CashSessionId",
                table: "Expenses",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CreatedByUserId",
                table: "Expenses",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_ExpenseCategoryId_ExpenseDateUtc",
                table: "Expenses",
                columns: new[] { "ExpenseCategoryId", "ExpenseDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_PaymentMethodId",
                table: "Expenses",
                column: "PaymentMethodId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_StoreId",
                table: "Expenses",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_UpdatedByUserId",
                table: "Expenses",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Expenses_ReversalOfExpenseId",
                table: "Expenses",
                column: "ReversalOfExpenseId",
                unique: true,
                filter: "\"ReversalOfExpenseId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_ClosedByUserId",
                table: "FiscalPeriods",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_StoreId_Name",
                table: "FiscalPeriods",
                columns: new[] { "StoreId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_StoreId_Status_StartDate_EndDate",
                table: "FiscalPeriods",
                columns: new[] { "StoreId", "Status", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_CreatedByUserId",
                table: "HeldSaleItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_HeldSaleId_LineNumber",
                table: "HeldSaleItems",
                columns: new[] { "HeldSaleId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_ProductBatchId",
                table: "HeldSaleItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_ProductId",
                table: "HeldSaleItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_ProductUnitId",
                table: "HeldSaleItems",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSaleItems_UpdatedByUserId",
                table: "HeldSaleItems",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_BranchId_HoldNumber",
                table: "HeldSales",
                columns: new[] { "BranchId", "HoldNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_BranchId_Status",
                table: "HeldSales",
                columns: new[] { "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_CashSessionId",
                table: "HeldSales",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_CreatedByUserId",
                table: "HeldSales",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_CustomerId",
                table: "HeldSales",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_DeviceRegistrationId",
                table: "HeldSales",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_HeldByUserId",
                table: "HeldSales",
                column: "HeldByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_StoreId",
                table: "HeldSales",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_HeldSales_UpdatedByUserId",
                table: "HeldSales",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_Status_ExpiresAtUtc",
                table: "IdempotencyKeys",
                columns: new[] { "Status", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_StoreId_Operation_IdempotencyKeyValue",
                table: "IdempotencyKeys",
                columns: new[] { "StoreId", "Operation", "IdempotencyKeyValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_BranchId_DocumentNumber",
                table: "JournalEntries",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_CreatedByUserId",
                table: "JournalEntries",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_FiscalPeriodId",
                table: "JournalEntries",
                column: "FiscalPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_PostedByUserId",
                table: "JournalEntries",
                column: "PostedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_SourceDocumentType_SourceDocumentId",
                table: "JournalEntries",
                columns: new[] { "SourceDocumentType", "SourceDocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_Status",
                table: "JournalEntries",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_StoreId_PostingDate",
                table: "JournalEntries",
                columns: new[] { "StoreId", "PostingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_UpdatedByUserId",
                table: "JournalEntries",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_JournalEntries_ReversalOfJournalEntryId",
                table: "JournalEntries",
                column: "ReversalOfJournalEntryId",
                unique: true,
                filter: "\"ReversalOfJournalEntryId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JournalLines_AccountId",
                table: "JournalLines",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalLines_CustomerId",
                table: "JournalLines",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalLines_JournalEntryId_LineNumber",
                table: "JournalLines",
                columns: new[] { "JournalEntryId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalLines_SupplierId",
                table: "JournalLines",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_LocalizedResources_CreatedByUserId",
                table: "LocalizedResources",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LocalizedResources_LanguageCode",
                table: "LocalizedResources",
                column: "LanguageCode");

            migrationBuilder.CreateIndex(
                name: "IX_LocalizedResources_StoreId_LanguageCode",
                table: "LocalizedResources",
                columns: new[] { "StoreId", "LanguageCode" });

            migrationBuilder.CreateIndex(
                name: "IX_LocalizedResources_StoreId_LanguageCode_ResourceNamespace_ResourceKey",
                table: "LocalizedResources",
                columns: new[] { "StoreId", "LanguageCode", "ResourceNamespace", "ResourceKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LocalizedResources_UpdatedByUserId",
                table: "LocalizedResources",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_BranchId",
                table: "NotificationLogs",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_Status_CreatedAtUtc",
                table: "NotificationLogs",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_StoreId_CreatedAtUtc",
                table: "NotificationLogs",
                columns: new[] { "StoreId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_UserId_Status",
                table: "NotificationLogs",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NumberSequences_BranchId_DocumentType_SeriesCode_PeriodKey",
                table: "NumberSequences",
                columns: new[] { "BranchId", "DocumentType", "SeriesCode", "PeriodKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NumberSequences_StoreId_DocumentType",
                table: "NumberSequences",
                columns: new[] { "StoreId", "DocumentType" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_AccountId",
                table: "PaymentMethods",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_CreatedByUserId",
                table: "PaymentMethods",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_DeletedByUserId",
                table: "PaymentMethods",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_StoreId_Code",
                table: "PaymentMethods",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_UpdatedByUserId",
                table: "PaymentMethods",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BranchId_DocumentNumber",
                table: "Payments",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_BranchId_PaidAtUtc",
                table: "Payments",
                columns: new[] { "BranchId", "PaidAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CashSessionId",
                table: "Payments",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CreatedByUserId",
                table: "Payments",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CustomerId_PaidAtUtc",
                table: "Payments",
                columns: new[] { "CustomerId", "PaidAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PaymentMethodId_PaidAtUtc",
                table: "Payments",
                columns: new[] { "PaymentMethodId", "PaidAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PurchaseId",
                table: "Payments",
                column: "PurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PurchaseReturnId",
                table: "Payments",
                column: "PurchaseReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SaleId",
                table: "Payments",
                column: "SaleId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SaleReturnId",
                table: "Payments",
                column: "SaleReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_StoreId",
                table: "Payments",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SupplierId_PaidAtUtc",
                table: "Payments",
                columns: new[] { "SupplierId", "PaidAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_UpdatedByUserId",
                table: "Payments",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Payments_ReversalOfPaymentId",
                table: "Payments",
                column: "ReversalOfPaymentId",
                unique: true,
                filter: "\"ReversalOfPaymentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Module",
                table: "Permissions",
                column: "Module");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_BranchId",
                table: "PrintJobs",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_CreatedByUserId",
                table: "PrintJobs",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_DeviceRegistrationId_Status_CreatedAtUtc",
                table: "PrintJobs",
                columns: new[] { "DeviceRegistrationId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_DocumentType_DocumentId",
                table: "PrintJobs",
                columns: new[] { "DocumentType", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_LanguageCode",
                table: "PrintJobs",
                column: "LanguageCode");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_ReceiptTemplateId",
                table: "PrintJobs",
                column: "ReceiptTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_StoreId",
                table: "PrintJobs",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_UpdatedByUserId",
                table: "PrintJobs",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_Barcode",
                table: "ProductBarcodes",
                column: "Barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_CreatedByUserId",
                table: "ProductBarcodes",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_ProductId",
                table: "ProductBarcodes",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_ProductUnitId",
                table: "ProductBarcodes",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_UpdatedByUserId",
                table: "ProductBarcodes",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ProductBarcodes_OnePrimaryPerProductUnit",
                table: "ProductBarcodes",
                columns: new[] { "ProductId", "ProductUnitId" },
                unique: true,
                filter: "\"IsPrimary\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_BranchId_ProductId_BatchNumber",
                table: "ProductBatches",
                columns: new[] { "BranchId", "ProductId", "BatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_BranchId_ProductId_ExpiryDate",
                table: "ProductBatches",
                columns: new[] { "BranchId", "ProductId", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_CreatedByUserId",
                table: "ProductBatches",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_ExpiryDate",
                table: "ProductBatches",
                column: "ExpiryDate");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_ProductId",
                table: "ProductBatches",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBatches_UpdatedByUserId",
                table: "ProductBatches",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductImages_CreatedByUserId",
                table: "ProductImages",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductImages_UpdatedByUserId",
                table: "ProductImages",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ProductImages_OnePrimaryPerProduct",
                table: "ProductImages",
                column: "ProductId",
                unique: true,
                filter: "\"IsPrimary\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_CreatedByUserId",
                table: "ProductPrices",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductId_IsActive",
                table: "ProductPrices",
                columns: new[] { "ProductId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductUnitId",
                table: "ProductPrices",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductUnitId_PriceType_EffectiveFromUtc",
                table: "ProductPrices",
                columns: new[] { "ProductUnitId", "PriceType", "EffectiveFromUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_UpdatedByUserId",
                table: "ProductPrices",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_BaseUnitId",
                table: "Products",
                column: "BaseUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_BrandId",
                table: "Products",
                column: "BrandId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CreatedByUserId",
                table: "Products",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_DeletedByUserId",
                table: "Products",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_StoreId_IsActive_IsDeleted",
                table: "Products",
                columns: new[] { "StoreId", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_StoreId_Name",
                table: "Products",
                columns: new[] { "StoreId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_StoreId_Sku",
                table: "Products",
                columns: new[] { "StoreId", "Sku" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_UpdatedByUserId",
                table: "Products",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductTranslations_CreatedByUserId",
                table: "ProductTranslations",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductTranslations_LanguageCode_Name",
                table: "ProductTranslations",
                columns: new[] { "LanguageCode", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductTranslations_ProductId_LanguageCode",
                table: "ProductTranslations",
                columns: new[] { "ProductId", "LanguageCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductTranslations_UpdatedByUserId",
                table: "ProductTranslations",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnits_CreatedByUserId",
                table: "ProductUnits",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnits_ProductId_UnitId",
                table: "ProductUnits",
                columns: new[] { "ProductId", "UnitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnits_UnitId",
                table: "ProductUnits",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnits_UpdatedByUserId",
                table: "ProductUnits",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ProductUnits_OneBaseUnitPerProduct",
                table: "ProductUnits",
                column: "ProductId",
                unique: true,
                filter: "\"IsBaseUnit\" = 1");

            migrationBuilder.CreateIndex(
                name: "UX_ProductUnits_OneDefaultPurchaseUnitPerProduct",
                table: "ProductUnits",
                column: "ProductId",
                unique: true,
                filter: "\"IsDefaultPurchaseUnit\" = 1");

            migrationBuilder.CreateIndex(
                name: "UX_ProductUnits_OneDefaultSaleUnitPerProduct",
                table: "ProductUnits",
                column: "ProductId",
                unique: true,
                filter: "\"IsDefaultSaleUnit\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseItems_ProductBatchId",
                table: "PurchaseItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseItems_ProductId",
                table: "PurchaseItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseItems_ProductUnitId",
                table: "PurchaseItems",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseItems_PurchaseId_LineNumber",
                table: "PurchaseItems",
                columns: new[] { "PurchaseId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_ProductBatchId",
                table: "PurchaseReturnItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_ProductId",
                table: "PurchaseReturnItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_ProductUnitId",
                table: "PurchaseReturnItems",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_PurchaseItemId",
                table: "PurchaseReturnItems",
                column: "PurchaseItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_PurchaseReturnId_LineNumber",
                table: "PurchaseReturnItems",
                columns: new[] { "PurchaseReturnId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_BranchId_DocumentNumber",
                table: "PurchaseReturns",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_BranchId_ReturnDateUtc",
                table: "PurchaseReturns",
                columns: new[] { "BranchId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_CashSessionId",
                table: "PurchaseReturns",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_CreatedByUserId",
                table: "PurchaseReturns",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_DeviceRegistrationId",
                table: "PurchaseReturns",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_OriginalPurchaseId_ReturnDateUtc",
                table: "PurchaseReturns",
                columns: new[] { "OriginalPurchaseId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_ProcessedByUserId",
                table: "PurchaseReturns",
                column: "ProcessedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_StoreId",
                table: "PurchaseReturns",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_SupplierId_ReturnDateUtc",
                table: "PurchaseReturns",
                columns: new[] { "SupplierId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_UpdatedByUserId",
                table: "PurchaseReturns",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PurchaseReturns_ReversalOfPurchaseReturnId",
                table: "PurchaseReturns",
                column: "ReversalOfPurchaseReturnId",
                unique: true,
                filter: "\"ReversalOfPurchaseReturnId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_BranchId_DocumentNumber",
                table: "Purchases",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_BranchId_PurchaseDateUtc",
                table: "Purchases",
                columns: new[] { "BranchId", "PurchaseDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_CreatedByUserId",
                table: "Purchases",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_Status",
                table: "Purchases",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_SupplierId_PurchaseDateUtc",
                table: "Purchases",
                columns: new[] { "SupplierId", "PurchaseDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_UpdatedByUserId",
                table: "Purchases",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Purchases_SupplierInvoiceNumber",
                table: "Purchases",
                columns: new[] { "StoreId", "SupplierId", "SupplierInvoiceNumber" },
                unique: true,
                filter: "\"SupplierInvoiceNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptTemplates_CreatedByUserId",
                table: "ReceiptTemplates",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptTemplates_DeletedByUserId",
                table: "ReceiptTemplates",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptTemplates_LanguageCode",
                table: "ReceiptTemplates",
                column: "LanguageCode");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptTemplates_StoreId_Code_LanguageCode",
                table: "ReceiptTemplates",
                columns: new[] { "StoreId", "Code", "LanguageCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptTemplates_UpdatedByUserId",
                table: "ReceiptTemplates",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ReceiptTemplates_Default",
                table: "ReceiptTemplates",
                columns: new[] { "StoreId", "DocumentType", "LanguageCode" },
                unique: true,
                filter: "\"IsDefault\" = 1 AND \"IsDeleted\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_GrantedByUserId",
                table: "RolePermissions",
                column: "GrantedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_PermissionId",
                table: "RolePermissions",
                columns: new[] { "RoleId", "PermissionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedByUserId",
                table: "Roles",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_DeletedByUserId",
                table: "Roles",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_StoreId_NormalizedName",
                table: "Roles",
                columns: new[] { "StoreId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_UpdatedByUserId",
                table: "Roles",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_ProductBatchId",
                table: "SaleItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_ProductId",
                table: "SaleItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_ProductUnitId",
                table: "SaleItems",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_SaleId_LineNumber",
                table: "SaleItems",
                columns: new[] { "SaleId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturnItems_ProductBatchId",
                table: "SaleReturnItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturnItems_ProductId",
                table: "SaleReturnItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturnItems_ProductUnitId",
                table: "SaleReturnItems",
                column: "ProductUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturnItems_SaleItemId",
                table: "SaleReturnItems",
                column: "SaleItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturnItems_SaleReturnId_LineNumber",
                table: "SaleReturnItems",
                columns: new[] { "SaleReturnId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_BranchId_DocumentNumber",
                table: "SaleReturns",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_BranchId_ReturnDateUtc",
                table: "SaleReturns",
                columns: new[] { "BranchId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_CashSessionId",
                table: "SaleReturns",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_CreatedByUserId",
                table: "SaleReturns",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_CustomerId_ReturnDateUtc",
                table: "SaleReturns",
                columns: new[] { "CustomerId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_DeviceRegistrationId",
                table: "SaleReturns",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_OriginalSaleId_ReturnDateUtc",
                table: "SaleReturns",
                columns: new[] { "OriginalSaleId", "ReturnDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_ProcessedByUserId",
                table: "SaleReturns",
                column: "ProcessedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_StoreId",
                table: "SaleReturns",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleReturns_UpdatedByUserId",
                table: "SaleReturns",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_SaleReturns_ReversalOfSaleReturnId",
                table: "SaleReturns",
                column: "ReversalOfSaleReturnId",
                unique: true,
                filter: "\"ReversalOfSaleReturnId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_BranchId_DocumentNumber",
                table: "Sales",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sales_BranchId_SaleDateUtc",
                table: "Sales",
                columns: new[] { "BranchId", "SaleDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_CashSessionId",
                table: "Sales",
                column: "CashSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_CreatedByUserId",
                table: "Sales",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_CustomerId_SaleDateUtc",
                table: "Sales",
                columns: new[] { "CustomerId", "SaleDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_DeviceRegistrationId",
                table: "Sales",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_SoldByUserId_SaleDateUtc",
                table: "Sales",
                columns: new[] { "SoldByUserId", "SaleDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_Status",
                table: "Sales",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_StoreId",
                table: "Sales",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_UpdatedByUserId",
                table: "Sales",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentItems_CreatedByUserId",
                table: "StockAdjustmentItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentItems_ProductBatchId",
                table: "StockAdjustmentItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentItems_ProductId",
                table: "StockAdjustmentItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentItems_StockAdjustmentId",
                table: "StockAdjustmentItems",
                column: "StockAdjustmentId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentItems_UpdatedByUserId",
                table: "StockAdjustmentItems",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_BranchId_AdjustmentDateUtc",
                table: "StockAdjustments",
                columns: new[] { "BranchId", "AdjustmentDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_BranchId_DocumentNumber",
                table: "StockAdjustments",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_CreatedByUserId",
                table: "StockAdjustments",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_PostedByUserId",
                table: "StockAdjustments",
                column: "PostedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_Status",
                table: "StockAdjustments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_StoreId",
                table: "StockAdjustments",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustments_UpdatedByUserId",
                table: "StockAdjustments",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StockAdjustments_ReversalOfAdjustmentId",
                table: "StockAdjustments",
                column: "ReversalOfAdjustmentId",
                unique: true,
                filter: "\"ReversalOfAdjustmentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockBalances_BranchId_ProductId",
                table: "StockBalances",
                columns: new[] { "BranchId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockBalances_ProductId",
                table: "StockBalances",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountItems_CountedByUserId",
                table: "StockCountItems",
                column: "CountedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountItems_CreatedByUserId",
                table: "StockCountItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountItems_ProductBatchId",
                table: "StockCountItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountItems_ProductId",
                table: "StockCountItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountItems_UpdatedByUserId",
                table: "StockCountItems",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StockCountItems_BatchProduct",
                table: "StockCountItems",
                columns: new[] { "StockCountId", "ProductId", "ProductBatchId" },
                unique: true,
                filter: "\"ProductBatchId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockCountItems_NonBatchProduct",
                table: "StockCountItems",
                columns: new[] { "StockCountId", "ProductId" },
                unique: true,
                filter: "\"ProductBatchId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_BranchId_CountDateUtc",
                table: "StockCounts",
                columns: new[] { "BranchId", "CountDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_BranchId_DocumentNumber",
                table: "StockCounts",
                columns: new[] { "BranchId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_CreatedByUserId",
                table: "StockCounts",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_PostedByUserId",
                table: "StockCounts",
                column: "PostedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_Status",
                table: "StockCounts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_StoreId",
                table: "StockCounts",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_UpdatedByUserId",
                table: "StockCounts",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StockCounts_StockAdjustmentId",
                table: "StockCounts",
                column: "StockAdjustmentId",
                unique: true,
                filter: "\"StockAdjustmentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_BranchId_ProductId_OccurredAtUtc",
                table: "StockMovements",
                columns: new[] { "BranchId", "ProductId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_CreatedByUserId",
                table: "StockMovements",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_OccurredAtUtc",
                table: "StockMovements",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductBatchId_OccurredAtUtc",
                table: "StockMovements",
                columns: new[] { "ProductBatchId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductId_OccurredAtUtc",
                table: "StockMovements",
                columns: new[] { "ProductId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SourceDocumentType_SourceDocumentId",
                table: "StockMovements",
                columns: new[] { "SourceDocumentType", "SourceDocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StoreId",
                table: "StockMovements",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "UX_StockMovements_ReversalOfMovementId",
                table: "StockMovements",
                column: "ReversalOfMovementId",
                unique: true,
                filter: "\"ReversalOfMovementId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferItems_CreatedByUserId",
                table: "StockTransferItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferItems_ProductBatchId",
                table: "StockTransferItems",
                column: "ProductBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferItems_ProductId",
                table: "StockTransferItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferItems_UpdatedByUserId",
                table: "StockTransferItems",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StockTransferItems_BatchProduct",
                table: "StockTransferItems",
                columns: new[] { "StockTransferId", "ProductId", "ProductBatchId" },
                unique: true,
                filter: "\"ProductBatchId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockTransferItems_NonBatchProduct",
                table: "StockTransferItems",
                columns: new[] { "StockTransferId", "ProductId" },
                unique: true,
                filter: "\"ProductBatchId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_CreatedByUserId",
                table: "StockTransfers",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_DispatchedByUserId",
                table: "StockTransfers",
                column: "DispatchedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_FromBranchId_TransferDateUtc",
                table: "StockTransfers",
                columns: new[] { "FromBranchId", "TransferDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_ReceivedByUserId",
                table: "StockTransfers",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_Status",
                table: "StockTransfers",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_StoreId_DocumentNumber",
                table: "StockTransfers",
                columns: new[] { "StoreId", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_ToBranchId_TransferDateUtc",
                table: "StockTransfers",
                columns: new[] { "ToBranchId", "TransferDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_UpdatedByUserId",
                table: "StockTransfers",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_Code",
                table: "Stores",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stores_CreatedByUserId",
                table: "Stores",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_DefaultLanguageCode",
                table: "Stores",
                column: "DefaultLanguageCode");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_UpdatedByUserId",
                table: "Stores",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_BranchId",
                table: "SupplierLedgerEntries",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_CreatedByUserId",
                table: "SupplierLedgerEntries",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_DocumentType_DocumentId",
                table: "SupplierLedgerEntries",
                columns: new[] { "DocumentType", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_JournalEntryId",
                table: "SupplierLedgerEntries",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_PaymentId",
                table: "SupplierLedgerEntries",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_StoreId_EntryDateUtc",
                table: "SupplierLedgerEntries",
                columns: new[] { "StoreId", "EntryDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_SupplierId_EntryDateUtc",
                table: "SupplierLedgerEntries",
                columns: new[] { "SupplierId", "EntryDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_SupplierId_Id",
                table: "SupplierLedgerEntries",
                columns: new[] { "SupplierId", "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_SupplierLedgerEntries_ReversalOfEntryId",
                table: "SupplierLedgerEntries",
                column: "ReversalOfEntryId",
                unique: true,
                filter: "\"ReversalOfEntryId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_CreatedByUserId",
                table: "Suppliers",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_DeletedByUserId",
                table: "Suppliers",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_StoreId_Code",
                table: "Suppliers",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_StoreId_IsActive_IsDeleted",
                table: "Suppliers",
                columns: new[] { "StoreId", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_StoreId_Name",
                table: "Suppliers",
                columns: new[] { "StoreId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_StoreId_Phone",
                table: "Suppliers",
                columns: new[] { "StoreId", "Phone" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_UpdatedByUserId",
                table: "Suppliers",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncConflicts_EntityType_EntityId",
                table: "SyncConflicts",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncConflicts_ResolvedByUserId",
                table: "SyncConflicts",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncConflicts_StoreId_Resolution",
                table: "SyncConflicts",
                columns: new[] { "StoreId", "Resolution" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncHistories_DeviceRegistrationId",
                table: "SyncHistories",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncHistories_StoreId_StartedAtUtc",
                table: "SyncHistories",
                columns: new[] { "StoreId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncQueue_BranchId",
                table: "SyncQueue",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncQueue_DeviceRegistrationId",
                table: "SyncQueue",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncQueue_EntityType_EntityId_Version",
                table: "SyncQueue",
                columns: new[] { "EntityType", "EntityId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SyncQueue_Status_NextAttemptAtUtc",
                table: "SyncQueue",
                columns: new[] { "Status", "NextAttemptAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncQueue_StoreId_OccurredAtUtc",
                table: "SyncQueue",
                columns: new[] { "StoreId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Units_Code",
                table: "Units",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_AssignedByUserId",
                table: "UserRoles",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                table: "UserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_UserId_RoleId",
                table: "UserRoles",
                columns: new[] { "UserId", "RoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedByUserId",
                table: "Users",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DeletedByUserId",
                table: "Users",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_HomeBranchId",
                table: "Users",
                column: "HomeBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_StoreId_IsActive_IsDeleted",
                table: "Users",
                columns: new[] { "StoreId", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_StoreId_NormalizedUserName",
                table: "Users",
                columns: new[] { "StoreId", "NormalizedUserName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_UpdatedByUserId",
                table: "Users",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_BranchId",
                table: "UserSessions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_DeviceRegistrationId",
                table: "UserSessions",
                column: "DeviceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_ExpiresAtUtc",
                table: "UserSessions",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_RefreshTokenHash",
                table: "UserSessions",
                column: "RefreshTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_TokenFamilyId",
                table: "UserSessions",
                column: "TokenFamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_UserId_ExpiresAtUtc",
                table: "UserSessions",
                columns: new[] { "UserId", "ExpiresAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Stores_StoreId",
                table: "Accounts",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Users_CreatedByUserId",
                table: "Accounts",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Users_DeletedByUserId",
                table: "Accounts",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Users_UpdatedByUserId",
                table: "Accounts",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSettings_Branches_BranchId",
                table: "AppSettings",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSettings_Stores_StoreId",
                table: "AppSettings",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSettings_Users_CreatedByUserId",
                table: "AppSettings",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSettings_Users_UpdatedByUserId",
                table: "AppSettings",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_Branches_BranchId",
                table: "AuditLogs",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_DeviceRegistrations_DeviceRegistrationId",
                table: "AuditLogs",
                column: "DeviceRegistrationId",
                principalTable: "DeviceRegistrations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_Stores_StoreId",
                table: "AuditLogs",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_Users_UserId",
                table: "AuditLogs",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BackupHistories_Stores_StoreId",
                table: "BackupHistories",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BackupHistories_Users_CreatedByUserId",
                table: "BackupHistories",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Stores_StoreId",
                table: "Branches",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Users_CreatedByUserId",
                table: "Branches",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Users_DeletedByUserId",
                table: "Branches",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Users_UpdatedByUserId",
                table: "Branches",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Stores_StoreId",
                table: "Brands",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Users_CreatedByUserId",
                table: "Brands",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Users_DeletedByUserId",
                table: "Brands",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Users_UpdatedByUserId",
                table: "Brands",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashRegisters_DeviceRegistrations_DeviceRegistrationId",
                table: "CashRegisters",
                column: "DeviceRegistrationId",
                principalTable: "DeviceRegistrations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashRegisters_Stores_StoreId",
                table: "CashRegisters",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashRegisters_Users_CreatedByUserId",
                table: "CashRegisters",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashRegisters_Users_DeletedByUserId",
                table: "CashRegisters",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashRegisters_Users_UpdatedByUserId",
                table: "CashRegisters",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Stores_StoreId",
                table: "CashSessions",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_ClosedByUserId",
                table: "CashSessions",
                column: "ClosedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_CreatedByUserId",
                table: "CashSessions",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_OpenedByUserId",
                table: "CashSessions",
                column: "OpenedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashSessions_Users_UpdatedByUserId",
                table: "CashSessions",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashTransactions_Expenses_ExpenseId",
                table: "CashTransactions",
                column: "ExpenseId",
                principalTable: "Expenses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashTransactions_Payments_PaymentId",
                table: "CashTransactions",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashTransactions_Stores_StoreId",
                table: "CashTransactions",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CashTransactions_Users_CreatedByUserId",
                table: "CashTransactions",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Stores_StoreId",
                table: "Categories",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Users_CreatedByUserId",
                table: "Categories",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Users_DeletedByUserId",
                table: "Categories",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Users_UpdatedByUserId",
                table: "Categories",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_Customers_CustomerId",
                table: "CustomerLedgerEntries",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_JournalEntries_JournalEntryId",
                table: "CustomerLedgerEntries",
                column: "JournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_Payments_PaymentId",
                table: "CustomerLedgerEntries",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_Stores_StoreId",
                table: "CustomerLedgerEntries",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_Users_CreatedByUserId",
                table: "CustomerLedgerEntries",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Stores_StoreId",
                table: "Customers",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Users_CreatedByUserId",
                table: "Customers",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Users_DeletedByUserId",
                table: "Customers",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Users_UpdatedByUserId",
                table: "Customers",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_Stores_StoreId",
                table: "DeviceRegistrations",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_Users_CreatedByUserId",
                table: "DeviceRegistrations",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_Users_RegisteredByUserId",
                table: "DeviceRegistrations",
                column: "RegisteredByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_Users_UpdatedByUserId",
                table: "DeviceRegistrations",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseCategories_Stores_StoreId",
                table: "ExpenseCategories",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseCategories_Users_CreatedByUserId",
                table: "ExpenseCategories",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseCategories_Users_DeletedByUserId",
                table: "ExpenseCategories",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseCategories_Users_UpdatedByUserId",
                table: "ExpenseCategories",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_PaymentMethods_PaymentMethodId",
                table: "Expenses",
                column: "PaymentMethodId",
                principalTable: "PaymentMethods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Stores_StoreId",
                table: "Expenses",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Users_CreatedByUserId",
                table: "Expenses",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Users_UpdatedByUserId",
                table: "Expenses",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalPeriods_Stores_StoreId",
                table: "FiscalPeriods",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalPeriods_Users_ClosedByUserId",
                table: "FiscalPeriods",
                column: "ClosedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_HeldSales_HeldSaleId",
                table: "HeldSaleItems",
                column: "HeldSaleId",
                principalTable: "HeldSales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_ProductBatches_ProductBatchId",
                table: "HeldSaleItems",
                column: "ProductBatchId",
                principalTable: "ProductBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_ProductUnits_ProductUnitId",
                table: "HeldSaleItems",
                column: "ProductUnitId",
                principalTable: "ProductUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_Products_ProductId",
                table: "HeldSaleItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_Users_CreatedByUserId",
                table: "HeldSaleItems",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSaleItems_Users_UpdatedByUserId",
                table: "HeldSaleItems",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Stores_StoreId",
                table: "HeldSales",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Users_CreatedByUserId",
                table: "HeldSales",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Users_HeldByUserId",
                table: "HeldSales",
                column: "HeldByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HeldSales_Users_UpdatedByUserId",
                table: "HeldSales",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_IdempotencyKeys_Stores_StoreId",
                table: "IdempotencyKeys",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Stores_StoreId",
                table: "JournalEntries",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Users_CreatedByUserId",
                table: "JournalEntries",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Users_PostedByUserId",
                table: "JournalEntries",
                column: "PostedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntries_Users_UpdatedByUserId",
                table: "JournalEntries",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalLines_Suppliers_SupplierId",
                table: "JournalLines",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LocalizedResources_Stores_StoreId",
                table: "LocalizedResources",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LocalizedResources_Users_CreatedByUserId",
                table: "LocalizedResources",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LocalizedResources_Users_UpdatedByUserId",
                table: "LocalizedResources",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NotificationLogs_Stores_StoreId",
                table: "NotificationLogs",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NotificationLogs_Users_UserId",
                table: "NotificationLogs",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NumberSequences_Stores_StoreId",
                table: "NumberSequences",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentMethods_Stores_StoreId",
                table: "PaymentMethods",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentMethods_Users_CreatedByUserId",
                table: "PaymentMethods",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentMethods_Users_DeletedByUserId",
                table: "PaymentMethods",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentMethods_Users_UpdatedByUserId",
                table: "PaymentMethods",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_PurchaseReturns_PurchaseReturnId",
                table: "Payments",
                column: "PurchaseReturnId",
                principalTable: "PurchaseReturns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Purchases_PurchaseId",
                table: "Payments",
                column: "PurchaseId",
                principalTable: "Purchases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_SaleReturns_SaleReturnId",
                table: "Payments",
                column: "SaleReturnId",
                principalTable: "SaleReturns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Sales_SaleId",
                table: "Payments",
                column: "SaleId",
                principalTable: "Sales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Stores_StoreId",
                table: "Payments",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Suppliers_SupplierId",
                table: "Payments",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Users_CreatedByUserId",
                table: "Payments",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Users_UpdatedByUserId",
                table: "Payments",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrintJobs_ReceiptTemplates_ReceiptTemplateId",
                table: "PrintJobs",
                column: "ReceiptTemplateId",
                principalTable: "ReceiptTemplates",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrintJobs_Stores_StoreId",
                table: "PrintJobs",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrintJobs_Users_CreatedByUserId",
                table: "PrintJobs",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrintJobs_Users_UpdatedByUserId",
                table: "PrintJobs",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_ProductUnits_ProductUnitId",
                table: "ProductBarcodes",
                column: "ProductUnitId",
                principalTable: "ProductUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_Products_ProductId",
                table: "ProductBarcodes",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_Users_CreatedByUserId",
                table: "ProductBarcodes",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_Users_UpdatedByUserId",
                table: "ProductBarcodes",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBatches_Products_ProductId",
                table: "ProductBatches",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBatches_Users_CreatedByUserId",
                table: "ProductBatches",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBatches_Users_UpdatedByUserId",
                table: "ProductBatches",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductImages_Products_ProductId",
                table: "ProductImages",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductImages_Users_CreatedByUserId",
                table: "ProductImages",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductImages_Users_UpdatedByUserId",
                table: "ProductImages",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductPrices_ProductUnits_ProductUnitId",
                table: "ProductPrices",
                column: "ProductUnitId",
                principalTable: "ProductUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductPrices_Products_ProductId",
                table: "ProductPrices",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductPrices_Users_CreatedByUserId",
                table: "ProductPrices",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductPrices_Users_UpdatedByUserId",
                table: "ProductPrices",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Stores_StoreId",
                table: "Products",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Users_CreatedByUserId",
                table: "Products",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Users_DeletedByUserId",
                table: "Products",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Users_UpdatedByUserId",
                table: "Products",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductTranslations_Users_CreatedByUserId",
                table: "ProductTranslations",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductTranslations_Users_UpdatedByUserId",
                table: "ProductTranslations",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductUnits_Users_CreatedByUserId",
                table: "ProductUnits",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductUnits_Users_UpdatedByUserId",
                table: "ProductUnits",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseItems_Purchases_PurchaseId",
                table: "PurchaseItems",
                column: "PurchaseId",
                principalTable: "Purchases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturnItems_PurchaseReturns_PurchaseReturnId",
                table: "PurchaseReturnItems",
                column: "PurchaseReturnId",
                principalTable: "PurchaseReturns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Purchases_OriginalPurchaseId",
                table: "PurchaseReturns",
                column: "OriginalPurchaseId",
                principalTable: "Purchases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Stores_StoreId",
                table: "PurchaseReturns",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Suppliers_SupplierId",
                table: "PurchaseReturns",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Users_CreatedByUserId",
                table: "PurchaseReturns",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Users_ProcessedByUserId",
                table: "PurchaseReturns",
                column: "ProcessedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Users_UpdatedByUserId",
                table: "PurchaseReturns",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Stores_StoreId",
                table: "Purchases",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Suppliers_SupplierId",
                table: "Purchases",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Users_CreatedByUserId",
                table: "Purchases",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Users_UpdatedByUserId",
                table: "Purchases",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReceiptTemplates_Stores_StoreId",
                table: "ReceiptTemplates",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReceiptTemplates_Users_CreatedByUserId",
                table: "ReceiptTemplates",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReceiptTemplates_Users_DeletedByUserId",
                table: "ReceiptTemplates",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReceiptTemplates_Users_UpdatedByUserId",
                table: "ReceiptTemplates",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RolePermissions_Roles_RoleId",
                table: "RolePermissions",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RolePermissions_Users_GrantedByUserId",
                table: "RolePermissions",
                column: "GrantedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Roles_Stores_StoreId",
                table: "Roles",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Roles_Users_CreatedByUserId",
                table: "Roles",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Roles_Users_DeletedByUserId",
                table: "Roles",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Roles_Users_UpdatedByUserId",
                table: "Roles",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleItems_Sales_SaleId",
                table: "SaleItems",
                column: "SaleId",
                principalTable: "Sales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturnItems_SaleReturns_SaleReturnId",
                table: "SaleReturnItems",
                column: "SaleReturnId",
                principalTable: "SaleReturns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturns_Sales_OriginalSaleId",
                table: "SaleReturns",
                column: "OriginalSaleId",
                principalTable: "Sales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturns_Stores_StoreId",
                table: "SaleReturns",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturns_Users_CreatedByUserId",
                table: "SaleReturns",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturns_Users_ProcessedByUserId",
                table: "SaleReturns",
                column: "ProcessedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleReturns_Users_UpdatedByUserId",
                table: "SaleReturns",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_Stores_StoreId",
                table: "Sales",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_Users_CreatedByUserId",
                table: "Sales",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_Users_SoldByUserId",
                table: "Sales",
                column: "SoldByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_Users_UpdatedByUserId",
                table: "Sales",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustmentItems_StockAdjustments_StockAdjustmentId",
                table: "StockAdjustmentItems",
                column: "StockAdjustmentId",
                principalTable: "StockAdjustments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustmentItems_Users_CreatedByUserId",
                table: "StockAdjustmentItems",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustmentItems_Users_UpdatedByUserId",
                table: "StockAdjustmentItems",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustments_Stores_StoreId",
                table: "StockAdjustments",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustments_Users_CreatedByUserId",
                table: "StockAdjustments",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustments_Users_PostedByUserId",
                table: "StockAdjustments",
                column: "PostedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockAdjustments_Users_UpdatedByUserId",
                table: "StockAdjustments",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCountItems_StockCounts_StockCountId",
                table: "StockCountItems",
                column: "StockCountId",
                principalTable: "StockCounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCountItems_Users_CountedByUserId",
                table: "StockCountItems",
                column: "CountedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCountItems_Users_CreatedByUserId",
                table: "StockCountItems",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCountItems_Users_UpdatedByUserId",
                table: "StockCountItems",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCounts_Stores_StoreId",
                table: "StockCounts",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCounts_Users_CreatedByUserId",
                table: "StockCounts",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCounts_Users_PostedByUserId",
                table: "StockCounts",
                column: "PostedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockCounts_Users_UpdatedByUserId",
                table: "StockCounts",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Stores_StoreId",
                table: "StockMovements",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Users_CreatedByUserId",
                table: "StockMovements",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_StockTransfers_StockTransferId",
                table: "StockTransferItems",
                column: "StockTransferId",
                principalTable: "StockTransfers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_Users_CreatedByUserId",
                table: "StockTransferItems",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferItems_Users_UpdatedByUserId",
                table: "StockTransferItems",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Stores_StoreId",
                table: "StockTransfers",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Users_CreatedByUserId",
                table: "StockTransfers",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Users_DispatchedByUserId",
                table: "StockTransfers",
                column: "DispatchedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Users_ReceivedByUserId",
                table: "StockTransfers",
                column: "ReceivedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Users_UpdatedByUserId",
                table: "StockTransfers",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Stores_Users_CreatedByUserId",
                table: "Stores",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Stores_Users_UpdatedByUserId",
                table: "Stores",
                column: "UpdatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql(SqliteSchemaSql.InitialImmutabilityTriggers);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Stores_StoreId",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Users_CreatedByUserId",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Users_DeletedByUserId",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Users_UpdatedByUserId",
                table: "Branches");

            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "BackupHistories");

            migrationBuilder.DropTable(
                name: "CashTransactions");

            migrationBuilder.DropTable(
                name: "CustomerLedgerEntries");

            migrationBuilder.DropTable(
                name: "HeldSaleItems");

            migrationBuilder.DropTable(
                name: "IdempotencyKeys");

            migrationBuilder.DropTable(
                name: "JournalLines");

            migrationBuilder.DropTable(
                name: "LocalizedResources");

            migrationBuilder.DropTable(
                name: "NotificationLogs");

            migrationBuilder.DropTable(
                name: "NumberSequences");

            migrationBuilder.DropTable(
                name: "PrintJobs");

            migrationBuilder.DropTable(
                name: "ProductBarcodes");

            migrationBuilder.DropTable(
                name: "ProductImages");

            migrationBuilder.DropTable(
                name: "ProductPrices");

            migrationBuilder.DropTable(
                name: "ProductTranslations");

            migrationBuilder.DropTable(
                name: "PurchaseReturnItems");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "SaleReturnItems");

            migrationBuilder.DropTable(
                name: "StockAdjustmentItems");

            migrationBuilder.DropTable(
                name: "StockBalances");

            migrationBuilder.DropTable(
                name: "StockCountItems");

            migrationBuilder.DropTable(
                name: "StockMovements");

            migrationBuilder.DropTable(
                name: "StockTransferItems");

            migrationBuilder.DropTable(
                name: "SupplierLedgerEntries");

            migrationBuilder.DropTable(
                name: "SyncConflicts");

            migrationBuilder.DropTable(
                name: "SyncHistories");

            migrationBuilder.DropTable(
                name: "SyncQueue");

            migrationBuilder.DropTable(
                name: "UserRoles");

            migrationBuilder.DropTable(
                name: "UserSessions");

            migrationBuilder.DropTable(
                name: "Expenses");

            migrationBuilder.DropTable(
                name: "HeldSales");

            migrationBuilder.DropTable(
                name: "ReceiptTemplates");

            migrationBuilder.DropTable(
                name: "PurchaseItems");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "SaleItems");

            migrationBuilder.DropTable(
                name: "StockCounts");

            migrationBuilder.DropTable(
                name: "StockTransfers");

            migrationBuilder.DropTable(
                name: "JournalEntries");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "ExpenseCategories");

            migrationBuilder.DropTable(
                name: "ProductBatches");

            migrationBuilder.DropTable(
                name: "ProductUnits");

            migrationBuilder.DropTable(
                name: "StockAdjustments");

            migrationBuilder.DropTable(
                name: "FiscalPeriods");

            migrationBuilder.DropTable(
                name: "PaymentMethods");

            migrationBuilder.DropTable(
                name: "PurchaseReturns");

            migrationBuilder.DropTable(
                name: "SaleReturns");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Accounts");

            migrationBuilder.DropTable(
                name: "Purchases");

            migrationBuilder.DropTable(
                name: "Sales");

            migrationBuilder.DropTable(
                name: "Brands");

            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropTable(
                name: "Units");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropTable(
                name: "CashSessions");

            migrationBuilder.DropTable(
                name: "Customers");

            migrationBuilder.DropTable(
                name: "CashRegisters");

            migrationBuilder.DropTable(
                name: "DeviceRegistrations");

            migrationBuilder.DropTable(
                name: "Stores");

            migrationBuilder.DropTable(
                name: "Languages");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Branches");
        }
    }
}
