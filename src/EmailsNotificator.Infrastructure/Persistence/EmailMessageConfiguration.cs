using EmailsNotificator.Domain.Emails;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmailsNotificator.Infrastructure.Persistence;

internal sealed class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    private const string MessageId = "EmailMessageId";

    public void Configure(EntityTypeBuilder<EmailMessage> builder)
    {
        builder.ToTable("EmailMessages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.ClientId).HasMaxLength(EmailMessage.MaxClientIdLength);
        builder.Property(m => m.IdempotencyKey).HasMaxLength(EmailMessage.MaxIdempotencyKeyLength);
        builder.Property(m => m.Subject).HasMaxLength(EmailMessage.MaxSubjectLength);
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // Queue selection.
        builder.HasIndex(m => new { m.Status, m.NextAttemptAt });
        builder.HasIndex(m => new { m.ClientId, m.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");

        builder.OwnsMany(m => m.Recipients, recipients =>
        {
            recipients.ToTable("EmailRecipients");
            recipients.WithOwner().HasForeignKey(MessageId);
            recipients.Property<int>("Id");
            recipients.HasKey(MessageId, "Id");
            recipients.Property(r => r.Type).HasConversion<string>().HasMaxLength(10);
            recipients.Property(r => r.Address)
                .HasConversion(address => address.Value, value => EmailAddress.Create(value))
                .HasMaxLength(EmailAddress.MaxLength);
        });

        builder.OwnsMany(m => m.Attempts, attempts =>
        {
            attempts.ToTable("EmailDeliveryAttempts");
            attempts.WithOwner().HasForeignKey(MessageId);
            attempts.HasKey(MessageId, nameof(DeliveryAttempt.Number));
            attempts.Property(a => a.Number).ValueGeneratedNever();
            attempts.Property(a => a.Error).HasMaxLength(DeliveryAttempt.MaxErrorLength);
        });

        // A regular relationship rather than an owned one: file contents are loaded only by an explicit Include.
        builder.HasMany(m => m.Attachments)
            .WithOne()
            .HasForeignKey(MessageId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EmailAttachmentConfiguration : IEntityTypeConfiguration<EmailAttachment>
{
    public void Configure(EntityTypeBuilder<EmailAttachment> builder)
    {
        builder.ToTable("EmailAttachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.FileName).HasMaxLength(EmailAttachment.MaxFileNameLength);
        builder.Property(a => a.ContentType).HasMaxLength(EmailAttachment.MaxContentTypeLength);
    }
}
