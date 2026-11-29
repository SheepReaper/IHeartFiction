using IHFiction.SharedKernel.Infrastructure;

using static IHFiction.Data.Stories.Domain.StoryType;

namespace IHFiction.SharedWeb.Features.Authoring;

public partial class StoryEditorService(
    AuthorWorkspaceService workspaceService,
    BookService bookService,
    ChapterService chapterService,
    StoryService storyService,
    WorkPublishingService publishingService)
{
    public void CreateNewStory(string storyType)
    {
        CurrentStory = StoryEditorModel.Create(storyType);
    }

    // Book support for MultiBook stories

    public async Task<Result<BookEditorModel>> AddNewBookAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStory?.Id is null)
        {
            return Errors.NoStoryId;
        }


        CreateBookBody newBook = new() { Title = $"New Book {CurrentStory.Books.Count + 1}", Description = string.Empty };
        Result<LinkedOfCreateBookResponse> result = await bookService.CreateBookAsync(CurrentStory.Id.Value, newBook, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError;
        }


        LinkedOfCreateBookResponse apiResult = result.Value;

        BookEditorModel bookModel = BookEditorModel.Create(
            apiResult.Id,
            apiResult.Title,
            apiResult.Description,
            CurrentStory.Books.Count,
            false
        );

        // Add to CurrentStory.Books, raise events, etc.
        CurrentStory.Books.Add(bookModel);

        return bookModel;
    }

    public Task<Result> DeleteBookAsync(BookEditorModel book)
    {
        if (CurrentStory is null)
        {
            return Task.FromResult(Result.Failure(Errors.NoStoryLoaded));
        }
        // TODO: Implement actual API call and logic
        // Remove from CurrentStory.Books, raise events, etc.

        CurrentStory.Books.Remove(book);
        return Task.FromResult(Result.Success());
    }

    private async Task<Result<ChapterEditorModel>> AddNewStoryChapterAsync(CancellationToken cancellationToken)
    {
        if (CurrentStory?.Id is null)
        {
            return Result.Failure<ChapterEditorModel>(Errors.NoStoryId);
        }


        CreateStoryChapterBody newChapter = new() { Title = $"New Chapter {CurrentStory.Chapters.Count + 1}", Content = "# New Chapter" };
        Result<LinkedOfCreateStoryChapterResponse> result = await chapterService.AddChapterToStoryAsync(CurrentStory.Id.Value, newChapter, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError;
        }


        LinkedOfCreateStoryChapterResponse apiResult = result.Value;

        ChapterEditorModel chapterModel = ChapterEditorModel.Create(
            apiResult.ChapterId,
            apiResult.ChapterTitle,
            apiResult.ChapterUpdatedAt.UtcDateTime,
            apiResult.ContentId,
            apiResult.Content,
            apiResult.Note1,
            apiResult.Note2,
            apiResult.ContentUpdatedAt.UtcDateTime,
            CurrentStory.Chapters.Count,
            apiResult.ChapterPublishedAt.HasValue
        );

        CurrentStory.Chapters.Add(chapterModel);

        return chapterModel;
    }

    private async Task<Result<ChapterEditorModel>> AddNewBookChapterAsync(CancellationToken cancellationToken)
    {
        if (CurrentBook?.Id is null)
        {
            return Result.Failure<ChapterEditorModel>(Errors.NoBookId);
        }


        CreateBookChapterBody newChapter = new() { Title = $"New Chapter {CurrentBook.Chapters.Count + 1}", Content = "# New Chapter" };
        Result<LinkedOfCreateBookChapterResponse> result = await bookService.AddChapterToBookAsync(CurrentBook.Id.Value, newChapter, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError;
        }


        LinkedOfCreateBookChapterResponse apiResult = result.Value;

        ChapterEditorModel chapterModel = ChapterEditorModel.Create(
            apiResult.ChapterId,
            apiResult.ChapterTitle,
            apiResult.ChapterUpdatedAt.UtcDateTime,
            apiResult.ContentId,
            apiResult.Content,
            apiResult.Note1,
            apiResult.Note2,
            apiResult.ContentUpdatedAt.UtcDateTime,
            CurrentBook.Chapters.Count,
            apiResult.ChapterPublishedAt.HasValue
        );

        CurrentBook.Chapters.Add(chapterModel);

        return chapterModel;
    }

    public async Task<Result<ChapterEditorModel>> AddNewChapterAsync(CancellationToken cancellationToken = default)
    {
        return CurrentStory is null
            ? Result.Failure<ChapterEditorModel>(Errors.NoStoryLoaded)
            : CurrentStory.StoryType switch
            {
                MultiBook => await AddNewBookChapterAsync(cancellationToken),
                MultiChapter => await AddNewStoryChapterAsync(cancellationToken),
                _ => Errors.InvalidStoryType
            };
    }

    public async Task<Result> DeleteChapterAsync(ChapterEditorModel chapter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chapter);

        if (CurrentStory is null)
        {
            return Result.Failure(Errors.NoStoryLoaded);
        }


        if (chapter.Id is null)
        {
            return Result.Failure<ChapterEditorModel>(Errors.NoStoryId);
        }


        Result result = await chapterService.DeleteChapterAsync(chapter.Id.Value, cancellationToken);

        if (result.IsFailure)
        {
            return result;
        }


        CurrentStory.Chapters.Remove(chapter);

        return Result.Success();
    }

    public async Task<Result<ChapterEditorModel>> LoadChapterAsync(Ulid chapterId, CancellationToken cancellationToken = default)
    {
        return CurrentStory is null
            ? Result.Failure<ChapterEditorModel>(Errors.NoStoryLoaded)
            : CurrentStory.StoryType switch
            {
                MultiBook => await LoadBookChapterAsync(chapterId, cancellationToken),
                MultiChapter => await LoadStoryChapterAsync(chapterId, cancellationToken),
                _ => Errors.InvalidStoryType
            };
    }

    private async Task<Result<ChapterEditorModel>> LoadBookChapterAsync(Ulid chapterId, CancellationToken cancellationToken)
    {
        Result<LinkedOfGetOwnChapterContentResponse> result = await workspaceService.GetCurrentAuthorChapterContentAsync(chapterId, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError; // Convert to generic Result<T>
        }


        LinkedOfGetOwnChapterContentResponse apiResult = result.Value;

        CurrentChapter = ChapterEditorModel.Create(
            apiResult.Id,
            apiResult.Title,
            apiResult.UpdatedAt.UtcDateTime,
            apiResult.ContentId,
            apiResult.Content,
            apiResult.Note1,
            apiResult.Note2,
            apiResult.ContentUpdatedAt.UtcDateTime,
            apiResult.Order,
            apiResult.PublishedAt.HasValue
        );

        if (CurrentBook is null)
        {
            return Errors.NoBookLoaded;
        }


        int index = CurrentBook.Chapters.ToList().FindIndex(c => c.Id == CurrentChapter.Id);

        if (index == -1)
        {
            return Errors.ChapterLoad;
        }


        await using (CurrentBook.SuppressDirty())
        {
            CurrentBook.Chapters[index] = CurrentChapter;
        }

        return CurrentChapter;
    }

    private async Task<Result<ChapterEditorModel>> LoadStoryChapterAsync(Ulid chapterId, CancellationToken cancellationToken)
    {
        Result<LinkedOfGetOwnChapterContentResponse> result = await workspaceService.GetCurrentAuthorChapterContentAsync(chapterId, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError; // Convert to generic Result<T>
        }


        LinkedOfGetOwnChapterContentResponse apiResult = result.Value;

        CurrentChapter = ChapterEditorModel.Create(
            apiResult.Id,
            apiResult.Title,
            apiResult.UpdatedAt.UtcDateTime,
            apiResult.ContentId,
            apiResult.Content,
            apiResult.Note1,
            apiResult.Note2,
            apiResult.ContentUpdatedAt.UtcDateTime,
            apiResult.Order,
            apiResult.PublishedAt.HasValue
        );

        if (CurrentStory is null)
        {
            return Errors.NoStoryLoaded;
        }


        int index = CurrentStory.Chapters.ToList().FindIndex(c => c.Id == CurrentChapter.Id);

        if (index == -1)
        {
            return Errors.ChapterLoad;
        }


        await using (CurrentStory.SuppressDirty())
        {
            CurrentStory.Chapters[index] = CurrentChapter;
        }

        return CurrentChapter;
    }

    public async Task<Result<BookEditorModel>> LoadBookAsync(Ulid bookId, CancellationToken cancellationToken = default)
    {
        Result<LinkedOfGetOwnBookContentResponse> result = await workspaceService.GetCurrentAuthorBookContentAsync(bookId, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError;
        }


        LinkedOfGetOwnBookContentResponse apiResult = result.Value;

        CurrentBook = BookEditorModel.Create(
            apiResult.Id,
            apiResult.Title,
            apiResult.Description,
            apiResult.Order,
            apiResult.PublishedAt.HasValue
        );

        await using (CurrentBook.SuppressDirty())
        {
            foreach (BookContentChapterItem? chapSummary in apiResult.Chapters)
            {
                CurrentBook.Chapters.Add(ChapterEditorModel.Create(
                    chapSummary.Id,
                    chapSummary.Title,
                    chapSummary.ChapterUpdatedAt.UtcDateTime,
                    chapSummary.ContentId,
                    chapSummary.Content,
                    chapSummary.Note1,
                    chapSummary.Note2,
                    chapSummary.ContentUpdatedAt.UtcDateTime,
                    chapSummary.Order,
                    chapSummary.ChapterPublishedAt.HasValue
                ));
            }
        }

        if (CurrentStory is null)
        {
            return Errors.NoStoryLoaded;
        }


        int index = CurrentStory.Books.ToList().FindIndex(c => c.Id == CurrentBook.Id);

        if (index == -1)
        {
            return Errors.BookLoad;
        }


        await using (CurrentStory.SuppressDirty())
        {
            CurrentStory.Books[index] = CurrentBook;
        }

        CurrentChapter = null;

        return CurrentBook;
    }

    private static string GetStoryTypeWithoutBooks(LinkedOfGetOwnStoryContentResponse story)
    {
        return story.Chapters.Count > 0 ? MultiChapter : SingleBody;
    }


    public async Task<Result<StoryEditorModel>> LoadStoryAsync(Ulid storyId, CancellationToken cancellationToken = default)
    {
        Result<LinkedOfGetOwnStoryContentResponse> result = await workspaceService.GetCurrentAuthorStoryContentAsync(storyId, null, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError; // Convert to generic Result<T>
        }


        LinkedOfGetOwnStoryContentResponse apiResult = result.Value;

        string storyType = apiResult.Books.Count > 0 ? MultiBook : GetStoryTypeWithoutBooks(apiResult);

        StoryEditorModel storyModel = StoryEditorModel.Create(
            storyType,
            apiResult.IsPublished,
            Enum.Parse<IHFiction.Data.Stories.Domain.StoryCompletionStatus>(apiResult.CompletionStatus, ignoreCase: false),
            apiResult.StoryId,
            apiResult.StoryTitle,
            apiResult.StoryDescription,
            apiResult.HasCoverImage,
            apiResult.StoryUpdatedAt.UtcDateTime,
            apiResult.ContentId,
            apiResult.Content,
            apiResult.Note1,
            apiResult.Note2,
            apiResult.ContentUpdatedAt?.UtcDateTime
        );

        foreach (string? tag in apiResult.Tags)
        {
            storyModel.Tags.Add(tag);
        }


        if (apiResult.Books.Count > 0 || apiResult.Chapters.Count > 0)
        {
            await using (storyModel.SuppressDirty())
            {
                foreach (BookSummaryItem? bookSummary in apiResult.Books)
                {
                    storyModel.Books.Add(BookEditorModel.Create(
                        bookSummary.Id,
                        bookSummary.Title,
                        bookSummary.Description,
                        bookSummary.Order,
                        bookSummary.PublishedAt.HasValue
                    ));
                }

                foreach (ChapterSummaryItem? chapterSummary in apiResult.Chapters)
                {
                    storyModel.Chapters.Add(ChapterEditorModel.Create(
                        chapterSummary.Id,
                        chapterSummary.Title,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        chapterSummary.Order,
                        false
                    ));
                }
            }
        }

        CurrentStory = storyModel;
        CurrentBook = null;
        CurrentChapter = null;

        return storyModel;
    }

    public async Task<Result> SaveStoryAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStory == null)
        {
            return Result.Failure(Errors.NoStoryLoaded);
        }


        if (!CurrentStory.Dirty)
        {
            return Result.Success(); // No changes to save
        }

        // Check if it's a new story

        if (CurrentStory.Id is null || CurrentStory.Id == Ulid.Empty)
        {
            CreateStoryBody createBody = new()

            {
                Title = CurrentStory.Title,
                Description = CurrentStory.Description,
                StoryType = CurrentStory.StoryType,
                CompletionStatus = CurrentStory.CompletionStatus.ToString()
            };

            Result<LinkedOfCreateStoryResponse> createResult = await storyService.CreateStoryAsync(createBody, null, cancellationToken);

            if (createResult.IsFailure)
            {
                return createResult.DomainError;
            }


            LinkedOfCreateStoryResponse apiResult = createResult.Value;

            await using (CurrentStory.SuppressDirty())
            {
                CurrentStory.Id = apiResult.Id;
                CurrentStory.HasCoverImage = false;
                CurrentStory.StoryUpdatedAt = apiResult.UpdatedAt.UtcDateTime;
                CurrentStory.Description = apiResult.Description;
                CurrentStory.Title = apiResult.Title;
                CurrentStory.CompletionStatus = Enum.Parse<IHFiction.Data.Stories.Domain.StoryCompletionStatus>(apiResult.CompletionStatus, ignoreCase: false);
                CurrentStory.StoryUpdatedAt = apiResult.UpdatedAt.UtcDateTime;
            }
        }
        else
        {
            // Save Story Metadata (only if not a new story or if metadata changed after initial creation)
            UpdateStoryMetadataBody updateMetadataBody = new()
            {
                Title = CurrentStory.Title,
                Description = CurrentStory.Description,
                CompletionStatus = CurrentStory.CompletionStatus.ToString()
            };
            Result<LinkedOfUpdateStoryMetadataResponse> result = await storyService.UpdateStoryMetadataAsync(CurrentStory.Id.Value, updateMetadataBody, null, cancellationToken);

            if (result.IsFailure)
            {
                return result.DomainError;
            }


            LinkedOfUpdateStoryMetadataResponse apiResult = result.Value;

            await using (CurrentStory.SuppressDirty())
            {
                CurrentStory.Id = apiResult.Id;
                CurrentStory.StoryUpdatedAt = apiResult.UpdatedAt.UtcDateTime;
                CurrentStory.Description = apiResult.Description;
                CurrentStory.Title = apiResult.Title;
                CurrentStory.CompletionStatus = Enum.Parse<IHFiction.Data.Stories.Domain.StoryCompletionStatus>(apiResult.CompletionStatus, ignoreCase: false);
                CurrentStory.StoryUpdatedAt = apiResult.UpdatedAt.UtcDateTime;
            }
        }

        // Save Story Content (if applicable)
        if (CurrentStory.StoryType == SingleBody)
        {
            UpdateStoryContentBody updateContentBody = new() { Content = CurrentStory.Content, Note1 = CurrentStory.Note1, Note2 = CurrentStory.Note2 };
            Result<LinkedOfUpdateStoryContentResponse> result = await storyService.UpdateStoryContentAsync(CurrentStory.Id.Value, updateContentBody, null, cancellationToken);

            if (result.IsFailure)
            {
                return result.DomainError;
            }


            LinkedOfUpdateStoryContentResponse apiResult = result.Value;

            await using (CurrentStory.SuppressDirty())
            {
                CurrentStory.Id = apiResult.StoryId;
                CurrentStory.Title = apiResult.StoryTitle;
                CurrentStory.ContentId = apiResult.ContentId;
                CurrentStory.Content = apiResult.Content;
                CurrentStory.Note1 = apiResult.Note1;
                CurrentStory.Note2 = apiResult.Note2;
                CurrentStory.ContentUpdatedAt = apiResult.ContentUpdatedAt.UtcDateTime;
                CurrentStory.StoryUpdatedAt = apiResult.StoryUpdatedAt.UtcDateTime;
            }
        }

        if (RemoveCoverOnSave && CurrentStory.Id.HasValue)
        {
            Result<LinkedOfDeleteStoryCoverResponse> deleteCoverResult = await storyService.DeleteStoryCoverAsync(CurrentStory.Id.Value, cancellationToken);

            if (deleteCoverResult.IsFailure)
            {
                return deleteCoverResult.DomainError;
            }


            await using (CurrentStory.SuppressDirty())
            {
                CurrentStory.HasCoverImage = deleteCoverResult.Value.HasCoverImage;
            }

            ClearPendingCoverState();
        }
        else if (PendingCoverContent is not null
            && !string.IsNullOrWhiteSpace(PendingCoverFileName)
            && !string.IsNullOrWhiteSpace(PendingCoverContentType)
            && CurrentStory.Id.HasValue)
        {
            await using MemoryStream pendingCoverStream = new(PendingCoverContent, writable: false);

            Result<LinkedOfUploadStoryCoverResponse> uploadCoverResult = await storyService.UploadStoryCoverAsync(
                CurrentStory.Id.Value,
                pendingCoverStream,
                PendingCoverFileName,
                PendingCoverContentType,
                cancellationToken);

            if (uploadCoverResult.IsFailure)
            {
                return uploadCoverResult.DomainError;
            }


            await using (CurrentStory.SuppressDirty())
            {
                CurrentStory.HasCoverImage = uploadCoverResult.Value.HasCoverImage;
            }

            ClearPendingCoverState();
        }

        // Save Chapters
        foreach (ChapterEditorModel chapter in CurrentStory.Chapters)
        {
            Result saveChapterResult = await SaveChapterAsync(chapter, cancellationToken);
            if (saveChapterResult.IsFailure)
            {
                return saveChapterResult;
            }

        }

        // Save Books and their Chapters
        foreach (BookEditorModel book in CurrentStory.Books)
        {
            Result saveBookResult = await SaveBookAsync(book, cancellationToken);
            if (saveBookResult.IsFailure)
            {
                return saveBookResult;
            }

        }

        CurrentStory.Dirty = false; // Re-evaluate dirty state after saving

        return Result.Success();
    }

    private async Task<Result> SaveChapterAsync(ChapterEditorModel chapter, CancellationToken cancellationToken)
    {
        if (!chapter.Dirty)
        {
            return Result.Success();
        }


        if (chapter.Id is null || chapter.Id == Ulid.Empty)
        {
            return Errors.NoChapterId;
        }

        // Save Chapter Metadata


        UpdateChapterMetadataBody updateMetadataBody = new() { Title = chapter.Title };
        Result<LinkedOfUpdateChapterMetadataResponse> metaResult = await chapterService.UpdateChapterMetadataAsync(chapter.Id.Value, updateMetadataBody, null, cancellationToken);

        if (metaResult.IsFailure)
        {
            return metaResult.DomainError;
        }


        await using (chapter.SuppressDirty())
        {
            LinkedOfUpdateChapterMetadataResponse updateMetadataResponse = metaResult.Value;
            chapter.Title = updateMetadataResponse.ChapterTitle;

            // Save Chapter Content
            UpdateChapterContentBody updateContentBody = new() { Content = chapter.Content, Note1 = chapter.Note1, Note2 = chapter.Note2 };
            Result<LinkedOfUpdateChapterContentResponse> contentResult = await chapterService.UpdateChapterContentAsync(chapter.Id.Value, updateContentBody, null, cancellationToken);

            if (contentResult.IsFailure)
            {
                return contentResult.DomainError;
            }


            LinkedOfUpdateChapterContentResponse updateContentResponse = contentResult.Value;

            chapter.Title = updateContentResponse.ChapterTitle;
            chapter.Content = updateContentResponse.Content;
            chapter.Note1 = updateContentResponse.Note1;
            chapter.Note2 = updateContentResponse.Note2;
        }

        chapter.Dirty = false; // Re-evaluate dirty state after saving

        return Result.Success();
    }

    private async Task<Result> SaveBookAsync(BookEditorModel book, CancellationToken cancellationToken)
    {
        if (!book.Dirty)
        {
            return Result.Success();
        }


        if (book.Id is null)
        {
            return Errors.NoBookId;
        }

        // Save Book Metadata if changed

        UpdateBookMetadataBody updateBookBody = new() { Title = book.Title, Description = book.Description };
        Result<LinkedOfUpdateBookMetadataResponse> result = await bookService.UpdateBookMetadataAsync(book.Id.Value, updateBookBody, cancellationToken);

        if (result.IsFailure)
        {
            return result.DomainError;
        }


        LinkedOfUpdateBookMetadataResponse updateBookResponse = result.Value;

        await using (book.SuppressDirty())
        {
            book.Title = updateBookResponse.Title;
            book.Description = updateBookResponse.Description;

            // Save Chapters within the book
            foreach (ChapterEditorModel chapter in book.Chapters)
            {
                Result saveChapterResult = await SaveChapterAsync(chapter, cancellationToken);
                if (saveChapterResult.IsFailure)
                {
                    return saveChapterResult;
                }

            }
        }

        book.Dirty = false; // Re-evaluate dirty state after saving

        return Result.Success();
    }

    public async Task<Result> ConvertStoryTypeAsync(string targetType, CancellationToken cancellationToken = default)
    {
        if (CurrentStory is null)
        {
            return Errors.NoStoryLoaded;
        }


        if (CurrentStory.Id is null)
        {
            return Errors.NoStoryId;
        }


        ConvertStoryTypeBody body = new() { TargetType = targetType };
        Result result = await storyService.ConvertStoryTypeAsync(CurrentStory.Id.Value, body, cancellationToken);

        if (result.IsSuccess)
        {
            await LoadStoryAsync(CurrentStory.Id.Value, cancellationToken);
        }


        return result;
    }

    public async Task<Result> PublishStoryAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStory is null)
        {
            return Errors.NoStoryLoaded;
        }


        if (CurrentStory.Id is null)
        {
            return Errors.NoStoryId;
        }


        if (!CurrentStory.IsPublished)
        {
            Result<LinkedOfPublishWorkResponse> result = await publishingService.PublishWorkAsync(CurrentStory.Id.Value, new(), null, cancellationToken);

            if (result.IsSuccess)
            {
                CurrentStory.IsPublished = true;
            }
            else
            {
                return result.DomainError;
            }

        }

        if (CurrentBook is not null && !CurrentBook.IsPublished)
        {
            if (CurrentBook.Id is null)
            {
                return Errors.NoBookId;
            }


            Result<LinkedOfPublishWorkResponse> result = await publishingService.PublishWorkAsync(CurrentBook.Id.Value, new(), null, cancellationToken);

            if (result.IsSuccess)
            {
                CurrentBook.IsPublished = true;
            }
            else
            {
                return result.DomainError;
            }

        }

        if (CurrentChapter is not null && !CurrentChapter.IsPublished)
        {
            if (CurrentChapter.Id is null)
            {
                return Errors.NoChapterId;
            }


            Result<LinkedOfPublishWorkResponse> result = await publishingService.PublishWorkAsync(CurrentChapter.Id.Value, new(), null, cancellationToken);

            if (result.IsSuccess)
            {
                CurrentChapter.IsPublished = true;
            }
            else
            {
                return result.DomainError;
            }

        }

        return Result.Success();
    }

    public void ClearChapter()
    {
        CurrentChapter = null;
    }

    public void ClearBook()
    {
        CurrentBook = null;
    }

    public void ClearStory()
    {
        CurrentStory = null;
    }

    internal void OnDirtyStateChanged(object? sender, DirtyStateChangedEventArgs args)
    {
        DirtyStateChanged?.Invoke(this, args);
    }

    public void Reset()
    {
        bool? wasDirty = CurrentStory?.Dirty;

        ClearChapter();
        ClearBook();
        ClearStory();
        ClearPendingCoverState();

        if (wasDirty == true)
        {

            DirtyStateChanged?.Invoke(this, new(false));
        }

    }
}
