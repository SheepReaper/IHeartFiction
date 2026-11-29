using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using IHFiction.Data.Stories.Domain;
using IHFiction.SharedKernel.Stories;

using MongoDB.Bson;

using static IHFiction.Data.Stories.Domain.StoryType;
using static IHFiction.SharedWeb.Features.Authoring.StoryEditorService;

namespace IHFiction.SharedWeb.Features.Authoring;

public class StoryEditorModel : INotifyPropertyChanged
{
    internal event EventHandler<DirtyStateChangedEventArgs>? DirtyStateChanged;
    public event PropertyChangedEventHandler? PropertyChanged;
    private bool _initializing = true;

    public Ulid? Id
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CoverImageUrl));
        }
    }

    public bool IsPublished { get; set; }
    public StoryCompletionStatus CompletionStatus
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }
    public ObjectId? ContentId { get; set; }
    public DateTime? ContentUpdatedAt { get; set; }
    public DateTime? StoryUpdatedAt { get; set; }
    public string StoryType { get; set; }
    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Blazor image bindings consume relative string paths directly.")]
    public string? CoverImageUrl => Id is { } storyId && storyId != Ulid.Empty && HasCoverImage
        ? StoryCoverRoutes.GetPath(storyId)
        : null;

    public bool HasCoverImage
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CoverImageUrl));
        }
    }

    public ObservableCollection<ChapterEditorModel> Chapters { get; } = [];
    public ObservableCollection<BookEditorModel> Books { get; } = [];
    public Collection<string> Tags { get; } = [];

    public bool HasChapters => Chapters.Count > 0;
    public bool HasBooks => Books.Count > 0;
    public bool HasChaptersOrBooks => HasChapters || HasBooks;

    public string? Title
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }

    public string? Description
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }

    public string? Content
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }

    public string? Note1
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }

    public string? Note2
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            OnPropertyChanged();
        }
    }

    public bool Dirty
    {
        get;
        set
        {
            if (value == field)
            {
                return;
            }


            field = value;
            if (_initializing)
            {
                return;
            }


            DirtyStateChanged?.Invoke(this, new(field));
        }
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new(propertyName));
    }

    private void BookPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        OnPropertyChanged();
    }

    private void ChaptersPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        OnPropertyChanged();
    }

    private StoryEditorModel(
        string storyType,
        bool isPublished,
        StoryCompletionStatus completionStatus,
        Ulid? storyId,
        string? title,
        string? description,
        bool hasCoverImage,
        DateTime? storyUpdatedAt,
        ObjectId? contentId,
        string? content,
        string? note1,
        string? note2,
        DateTime? contentUpdatedAt
    )
    {
        Id = storyId;
        IsPublished = isPublished;
        CompletionStatus = completionStatus;
        ContentId = contentId;
        ContentUpdatedAt = contentUpdatedAt;
        StoryUpdatedAt = storyUpdatedAt;
        StoryType = storyType;
        HasCoverImage = hasCoverImage;
        Title = title;
        Description = description;
        Content = content;
        Note1 = note1;
        Note2 = note2;

        PropertyChanged += (sender, args) =>
        {
            Console.WriteLine($"Property changed: {args.PropertyName}, sender: {sender?.GetType().Name}, suppressing: {_initializing}, previously dirty: {Dirty}");
            if (_initializing)
            {
                return;
            }


            if (!Dirty)
            {
                Dirty = true;
            }

        };

        Books.CollectionChanged += (sender, args) =>
        {
            // Handle book removal
            if ((args.Action == NotifyCollectionChangedAction.Remove || args.Action == NotifyCollectionChangedAction.Replace || args.Action == NotifyCollectionChangedAction.Reset) && args.OldItems is not null)
            {

                foreach (BookEditorModel oldItem in args.OldItems.Cast<BookEditorModel>())
                {
                    oldItem.PropertyChanged -= BookPropertyChanged;
                }
            }

            // Handle new book addition

            if ((args.Action == NotifyCollectionChangedAction.Add || args.Action == NotifyCollectionChangedAction.Replace) && args.NewItems is not null)
            {

                foreach (BookEditorModel newItem in args.NewItems.Cast<BookEditorModel>())
                {
                    newItem.PropertyChanged += BookPropertyChanged;
                }
            }


            OnPropertyChanged(nameof(Books));
        };

        Chapters.CollectionChanged += (sender, args) =>
        {
            // Handle chapter removal
            if ((args.Action == NotifyCollectionChangedAction.Remove || args.Action == NotifyCollectionChangedAction.Replace || args.Action == NotifyCollectionChangedAction.Reset) && args.OldItems is not null)
            {

                foreach (ChapterEditorModel oldItem in args.OldItems.Cast<ChapterEditorModel>())
                {
                    oldItem.PropertyChanged -= ChaptersPropertyChanged;
                }
            }

            // Handle chapter addition

            if ((args.Action == NotifyCollectionChangedAction.Add || args.Action == NotifyCollectionChangedAction.Replace) && args.NewItems is not null)
            {

                foreach (ChapterEditorModel newItem in args.NewItems.Cast<ChapterEditorModel>())
                {
                    newItem.PropertyChanged += ChaptersPropertyChanged;
                }
            }


            OnPropertyChanged(nameof(Chapters));
        };
    }

    public static StoryEditorModel Create(
        string storyType,
        bool isPublished,
        StoryCompletionStatus completionStatus,
        Ulid storyId,
        string? title,
        string? description,
        bool hasCoverImage,
        DateTime storyUpdatedAt,
        ObjectId? contentId,
        string? content,
        string? note1,
        string? note2,
        DateTime? contentUpdatedAt
    )
    {
        return new(
        storyType,
        isPublished,
        completionStatus,
        storyId,
        title,
        description,
        hasCoverImage,
        storyUpdatedAt,
        contentId,
        content,
        note1,
        note2,
        contentUpdatedAt
    )
        { _initializing = false };
    }


    public static StoryEditorModel Create(string storyType)
    {
        return new(storyType, false, StoryCompletionStatus.InProgress, null, null, null, false, null, null, null, null, null, null) { _initializing = false };
    }


    public static StoryEditorModel CreateSingleBody()
    {
        return Create(SingleBody);
    }


    public static StoryEditorModel CreateMultiBook()
    {
        return Create(MultiBook);
    }


    public static StoryEditorModel CreateMultiChapter()
    {
        return Create(MultiChapter);
    }


    public IAsyncDisposable SuppressDirty()
    {
        return new SuppressDirtyContext(this);
    }


    private sealed class SuppressDirtyContext : IAsyncDisposable
    {
        private readonly StoryEditorModel _model;
        private readonly bool _prevInitState;

        public SuppressDirtyContext(StoryEditorModel model)
        {
            _model = model;
            _prevInitState = model._initializing;
            model._initializing = true;
        }

        public ValueTask DisposeAsync()
        {
            _model._initializing = _prevInitState;

            return ValueTask.CompletedTask;
        }
    }
}
