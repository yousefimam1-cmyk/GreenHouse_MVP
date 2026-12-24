// Stand-ins for Tools/mobile/compile_check.py that Tests/Headless/Fake*.cs do not have.
namespace UnityEngine { public class DisallowMultipleComponent : System.Attribute { } }
namespace UnityEngine.Rendering { public class SupportedOnRenderPipelineAttribute : System.Attribute { public SupportedOnRenderPipelineAttribute(params System.Type[] t) { } } }
