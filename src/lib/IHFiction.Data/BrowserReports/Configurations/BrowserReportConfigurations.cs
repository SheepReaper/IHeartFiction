using IHFiction.Data.BrowserReports.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IHFiction.Data.BrowserReports.Configurations;

internal sealed class CspViolationReportRecordConfiguration : IEntityTypeConfiguration<CspViolationReportRecord>
{
    public void Configure(EntityTypeBuilder<CspViolationReportRecord> builder)
    {
        builder.ToTable("csp_violation_reports");

        builder.Property(static report => report.Fingerprint)
            .HasColumnName("fingerprint")
            .HasMaxLength(64);

        builder.Property(static report => report.EffectiveDirective)
            .HasColumnName("effective_directive")
            .HasMaxLength(200);

        builder.Property(static report => report.BlockedResource)
            .HasColumnName("blocked_url")
            .HasMaxLength(2000);

        builder.Property(static report => report.DocumentResource)
            .HasColumnName("document_url")
            .HasMaxLength(2000);

        builder.Property(static report => report.SourceFile)
            .HasColumnName("source_file")
            .HasMaxLength(2000);

        builder.Property(static report => report.StatusCode)
            .HasColumnName("status_code");

        builder.Property(static report => report.Disposition)
            .HasColumnName("disposition")
            .HasMaxLength(50);

        builder.Property(static report => report.OriginalPolicy)
            .HasColumnName("original_policy")
            .HasMaxLength(4000);

        builder.Property(static report => report.FirstSeenAt)
            .HasColumnName("first_seen_at");

        builder.Property(static report => report.LastSeenAt)
            .HasColumnName("last_seen_at");

        builder.Property(static report => report.OccurrenceCount)
            .HasColumnName("occurrence_count");

        builder.Property(static report => report.LastUserAgent)
            .HasColumnName("last_user_agent")
            .HasMaxLength(1000);

        builder.Property(static report => report.LastSample)
            .HasColumnName("last_sample")
            .HasMaxLength(2000);

        builder.Property(static report => report.LastLineNumber)
            .HasColumnName("last_line_number");

        builder.Property(static report => report.LastColumnNumber)
            .HasColumnName("last_column_number");

        builder.HasIndex(static report => report.Fingerprint)
            .IsUnique();
    }
}

internal sealed class BrowserReportPayloadRecordConfiguration : IEntityTypeConfiguration<BrowserReportPayloadRecord>
{
    public void Configure(EntityTypeBuilder<BrowserReportPayloadRecord> builder)
    {
        builder.ToTable("browser_report_payloads");

        builder.Property(static report => report.ReportType)
            .HasColumnName("report_type")
            .HasMaxLength(200);

        builder.Property(static report => report.PayloadHash)
            .HasColumnName("payload_hash")
            .HasMaxLength(64);

        builder.Property(static report => report.PayloadJson)
            .HasColumnName("payload_json")
            .HasColumnType("jsonb");

        builder.Property(static report => report.ReportResource)
            .HasColumnName("report_url")
            .HasMaxLength(2000);

        builder.Property(static report => report.SummaryKey)
            .HasColumnName("summary_key")
            .HasMaxLength(500);

        builder.Property(static report => report.SummaryMessage)
            .HasColumnName("summary_message")
            .HasMaxLength(2000);

        builder.Property(static report => report.BlockedResource)
            .HasColumnName("blocked_resource")
            .HasMaxLength(2000);

        builder.Property(static report => report.SourceFile)
            .HasColumnName("source_file")
            .HasMaxLength(2000);

        builder.Property(static report => report.LineNumber)
            .HasColumnName("line_number");

        builder.Property(static report => report.ColumnNumber)
            .HasColumnName("column_number");

        builder.Property(static report => report.Disposition)
            .HasColumnName("disposition")
            .HasMaxLength(50);

        builder.Property(static report => report.FirstSeenAt)
            .HasColumnName("first_seen_at");

        builder.Property(static report => report.LastSeenAt)
            .HasColumnName("last_seen_at");

        builder.Property(static report => report.OccurrenceCount)
            .HasColumnName("occurrence_count");

        builder.Property(static report => report.LastUserAgent)
            .HasColumnName("last_user_agent")
            .HasMaxLength(1000);

        builder.HasIndex(static report => new { report.ReportType, report.PayloadHash })
            .IsUnique();
    }
}
