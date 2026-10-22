using System;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>
    /// Declares how an enum field should resolve its Property Database in the Inspector.
    /// A field can resolve through the globally registered concrete Database type, or through
    /// a sibling serialized ScriptableObject field on the same inspected object.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class PropertyDatabaseLinkAttribute : PropertyAttribute
    {
        public Type DatabaseType { get; }
        public string DatabaseFieldName { get; }

        public PropertyDatabaseLinkAttribute(Type databaseType)
        {
            DatabaseType = databaseType;
        }

        /// <summary>
        /// Resolves through a sibling serialized Database field. This is intended for
        /// editor-only tools that deliberately choose their own Database asset rather
        /// than reading the runtime PropertyDatabaseManager registration.
        /// </summary>
        public PropertyDatabaseLinkAttribute(string databaseFieldName)
        {
            DatabaseFieldName = databaseFieldName;
        }
    }
}
