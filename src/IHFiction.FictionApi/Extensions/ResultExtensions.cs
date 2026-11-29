using System.Dynamic;
using System.Globalization;

using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Infrastructure;

namespace IHFiction.FictionApi.Extensions;

internal static class ResultExtensions
{
    extension(Result result)
    {
        public IResult ToResult(Func<IResult> successMapper)
        {
            return result.IsSuccess
                ? successMapper.Invoke()
                : result.DomainError.ToProblemDetailsResult();

        }

        public IResult ToOkResult()
        {
            return ToResult(result, static () => Results.Ok());
        }


        public IResult ToDeletedResult()
        {
            return ToResult(result, Results.NoContent);
        }
    }

    extension<T>(Result<T> result)
    {
        public IResult ToResult(Func<T, IResult> successMapper)
        {
            return result.IsSuccess
                ? successMapper.Invoke(result.Value)
                : result.DomainError.ToProblemDetailsResult();
        }

        public IResult ToResult(Func<ExpandoObject, IResult> successMapper, IDataShapingSupport shapeQuery)
        {
            return result.IsSuccess
                ? successMapper.Invoke(result.Value.ShapeData(shapeQuery))
                : result.DomainError.ToProblemDetailsResult();
        }

        public IResult ToOkResult()
        {
            return ToResult(result, static ok => Results.Ok(ok));
        }


        public IResult ToOkResult(IDataShapingSupport shapeQuery)
        {
            return ToResult(result, static shaped => Results.Ok(shaped), shapeQuery);
        }


        public IResult ToCreatedResult(string path)
        {
            return ToResult(result, created => Results.Created(new Uri(path.ToString(CultureInfo.InvariantCulture), UriKind.Relative), created));
        }


        public IResult ToCreatedResult(string path, IDataShapingSupport shapeQuery)
        {
            return ToResult(result, shaped => Results.Created(new Uri(path.ToString(CultureInfo.InvariantCulture), UriKind.Relative), shaped), shapeQuery);
        }


        public IResult ToDeletedResult()
        {
            return ToResult(result, static deleted => Results.NoContent());
        }
    }
}
