using NJsonSchema;
using NJsonSchema.CodeGeneration.CSharp;

namespace IHFiction.SourceGenerators;

internal sealed class CustomFormatTypeResolver(CSharpGeneratorSettings settings) : CSharpTypeResolver(settings)
{
    public override string Resolve(JsonSchema schema, bool isNullable, string? typeNameHint)
    {
        JsonSchema actual = schema.ActualTypeSchema;

        return actual.Type != JsonObjectType.String || actual.IsEnumeration
            ? base.Resolve(schema, isNullable, typeNameHint)
            : ResolveStringFormat(actual.Format, schema, isNullable, typeNameHint);
    }

    private string ResolveStringFormat(string? format, JsonSchema schema, bool isNullable, string? typeNameHint)
    {
        return format switch
            {
                "objectid" => isNullable ? "MongoDB.Bson.ObjectId?" : "MongoDB.Bson.ObjectId",
                "ulid" => isNullable ? "System.Ulid?" : "System.Ulid",
                _ => base.Resolve(schema, isNullable, typeNameHint)
            };
    }
}
