namespace IHFiction.SharedKernel.Entities;

public interface ISoftDeletable
{
    DateTime? DeletedAt { get; set; }

    bool IsDeleted => DeletedAt.HasValue;
}
