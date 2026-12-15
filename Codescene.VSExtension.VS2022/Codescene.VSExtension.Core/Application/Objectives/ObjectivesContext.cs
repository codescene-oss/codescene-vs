// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public sealed class ObjectivesContext
    {
        public ObjectivesContext(bool active, bool settled, string repoPath)
        {
            Active = active;
            Settled = settled;
            RepoPath = repoPath;
        }

        public static ObjectivesContext None { get; } = new ObjectivesContext(false, false, null);

        public bool Active { get; }

        public bool Settled { get; }

        public string RepoPath { get; }

        public static ObjectivesContext From(AuthSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return None;
            }

            var signedIn = AuthStatusFields.State(snapshot.Status) == AuthConstants.States.SIGNEDIN;
            return new ObjectivesContext(snapshot.Active, signedIn && !snapshot.Syncing, snapshot.Repo?.Path);
        }
    }
}
