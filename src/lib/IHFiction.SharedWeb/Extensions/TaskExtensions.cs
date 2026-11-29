using IHFiction.SharedKernel.Infrastructure;

namespace IHFiction.SharedWeb.Extensions;

public static class TaskExtensions
{
    extension<TValue>(Task<TValue> task)
    {
        public async ValueTask<Result<TValue>> HandleApiException()
        {
            try
            {
                TValue? result = await task;
                return result;
            }
            catch (ApiException ex)
            {
                return ex.ToDomainError();
            }
        }
    }

    extension(Task task)
    {
        public async ValueTask<Result> HandleApiException()
        {
            try
            {
                await task;
                return Result.Success();
            }
            catch (ApiException ex)
            {
                return ex.ToDomainError();
            }
        }
    }

}