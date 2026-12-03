using System.Text;
using Sc2GameSummary.Bsn;

namespace Sc2GameSummary.Tests.Fixtures;

internal static class BsnTestSchema
{
    internal static BsnSchema Instance { get; } = LoadTypes("""
        {"typeId":1,"kind":"Int","name":"SmallInt","bounds":{"base":-10,"bound":10}},
        {"typeId":2,"kind":"Bool"},
        {"typeId":3,"kind":"FourCC"},
        {"typeId":4,"kind":"Real32"},
        {"typeId":5,"kind":"Real64"},
        {"typeId":6,"kind":"Blob","bounds":{"lower":0,"upper":4}},
        {"typeId":7,"kind":"String","bounds":{"base":0,"bound":1}},
        {"typeId":8,"kind":"AsciiString","bounds":{"base":0,"bound":2}},
        {"typeId":9,"kind":"BitArray","bounds":{"lower":0,"upper":9}},
        {"typeId":10,"kind":"Null"},
        {"typeId":11,"kind":"Optional","innerTypeId":1},
        {"typeId":12,"kind":"Array","elementTypeId":1,"bounds":{"lower":0,"upper":2}},
        {"typeId":13,"kind":"Choice","bounds":{"base":0,"bound":3},"variants":[
          {"tagValue":0,"name":"Watcher","typeId":10},
          {"tagValue":1,"name":"Participant","typeId":1}]},
        {"typeId":14,"kind":"Struct","fields":[
          {"tag":0,"name":"number","typeId":1},
          {"tag":1,"name":"optional","typeId":11},
          {"tag":2,"name":"marker","typeId":10},
          {"tag":3,"name":"code","typeId":3}]},
        {"typeId":15,"kind":"DynArray","innerTypeId":16,"name":"Alias"},
        {"typeId":16,"kind":"DynArray","innerTypeId":1},
        {"typeId":17,"kind":"Enum","bounds":{"base":0,"bound":10},"enumValues":[
          {"value":1,"name":"First"},{"value":1,"name":"Alias"},{"value":2,"name":"Two"}]},
        {"typeId":18,"kind":"Array","elementTypeId":10,"bounds":{"lower":0,"upper":5}},
        {"typeId":19,"kind":"Optional","innerTypeId":19},
        {"typeId":20,"kind":"Struct","fields":[{"tag":0,"name":"self","typeId":20}]}
        """);

    internal static BsnSchema LoadTypes(string definitions) => BsnSchema.Load(
        Encoding.UTF8.GetBytes("{\"build\":96921,\"catalogs\":{\"Test\":{\"types\":[" + definitions + "]}}}"), "Test");
}
