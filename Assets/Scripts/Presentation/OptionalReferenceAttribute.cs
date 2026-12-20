// OptionalReferenceAttribute.cs — marks an object-reference field of a UTCG.Presentation
// component that may be left empty on purpose (the Soul Library of the two controllers:
// without it the Souls are shown without a picture). UtcgSceneGuard still
// reloads the scene when such a field is empty after a recompile, in case the scene was read
// while scripts were compiling, but it does not call an empty one a broken scene.
using System;

namespace UTCG.Presentation
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class OptionalReferenceAttribute : Attribute { }
}
