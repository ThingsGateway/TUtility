using System.Runtime.Serialization;
using System.Xml.Serialization;

namespace TUtility;

/// <summary>向基础对象池公开资源的释放状态，防止已经释放的实例再次入池。</summary>
public interface IDisposableValue
{
    /// <summary>实例是否已经释放。</summary>
    [XmlIgnore, IgnoreDataMember]
    Boolean DisposedValue { get; }
}
