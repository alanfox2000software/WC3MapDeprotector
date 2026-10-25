using System.Collections;

namespace WC3MapDeprotector;

public static class ReflectionExtensions
{
    public static object ToGenericListOfType(this IList source, Type type)
    {
        Type listType = typeof(List<>).MakeGenericType(type);
        var constructor = listType.GetConstructor(Type.EmptyTypes);
        if (constructor == null)
        {
            throw new InvalidOperationException($"The type {listType.FullName} does not have a parameterless constructor.");
        }

        var genericList = (IList)constructor.Invoke(null);
        foreach (var item in source)
        {
            genericList.Add(item);
        }

        return genericList;
    }
}