using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Vocab
{
	// The data files are read with JavaScriptSerializer, which on .NET Framework matches JSON names to
	// members ignoring case. A computed property "Style" next to the stored "style" is written into the
	// file and makes reading it back fail (1.4.0 preview: boards stopped saving). Wine/Mono does not
	// show the failure, so the shape of every stored type is checked here instead:
	//   - no two public members whose names differ only in case;
	//   - every public property is read-write (computed values are methods).
	public static class JsonShape
	{
		public static readonly Type[] Roots = { typeof(Database), typeof(BoardBook), typeof(UserSettings), typeof(MistakeBook) };

		public static List<string> Problems()
		{
			var problems = new List<string>();
			var seen = new HashSet<Type>();
			var queue = new Queue<Type>(Roots);
			while (queue.Count > 0)
			{
				var type = queue.Dequeue();
				if (!seen.Add(type))
					continue;
				var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0).ToList();
				var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance).ToList();
				var names = properties.Select(p => p.Name).Concat(fields.Select(f => f.Name)).ToList();
				foreach (var clash in names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
					problems.Add(type.Name + ": " + string.Join(" / ", clash));
				foreach (var property in properties)
				{
					if (property.GetGetMethod() != null && property.GetSetMethod() == null)
						problems.Add(type.Name + "." + property.Name + " is read-only (make it a method)");
				}
				foreach (var member in properties.Select(p => p.PropertyType).Concat(fields.Select(f => f.FieldType)))
				{
					foreach (var inner in Expand(member))
					{
						if (inner.Namespace == "Vocab" && inner.IsClass && !seen.Contains(inner))
							queue.Enqueue(inner);
					}
				}
			}
			return problems;
		}

		private static IEnumerable<Type> Expand(Type type)
		{
			yield return type;
			if (type.IsArray)
			{
				foreach (var t in Expand(type.GetElementType()))
					yield return t;
			}
			if (type.IsGenericType)
			{
				foreach (var argument in type.GetGenericArguments())
				{
					foreach (var t in Expand(argument))
						yield return t;
				}
			}
		}
	}
}
