using System.Dynamic;

namespace IHFiction.SharedKernel.DataShaping;

public static class Extensions
{
    extension<T>(T data)
    {
        public ExpandoObject ShapeData(IDataShapingSupport request)
        {
            return DataShapingService.ShapeData(data, request?.Fields);
        }


        public ExpandoObject ShapeData(string? fields)
        {
            return DataShapingService.ShapeData(data, fields);
        }
    }

    extension<T>(IQueryable<T> query)
    {
        public IQueryable<T> ShapeProjection(IDataShapingSupport? request)
        {
            return DataShapingService.ShapeProjection(query, request?.Fields);
        }


        public IQueryable<T> ShapeProjection(string? fields)
        {
            return DataShapingService.ShapeProjection(query, fields);
        }
    }
}
