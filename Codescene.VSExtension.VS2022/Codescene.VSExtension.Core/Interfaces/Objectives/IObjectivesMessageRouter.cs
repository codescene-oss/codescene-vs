// Copyright (c) CodeScene. All rights reserved.

using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Interfaces.Objectives
{
    public interface IObjectivesMessageRouter
    {
        Task<bool> TryRouteAsync(string messageType, JToken payload);
    }
}
