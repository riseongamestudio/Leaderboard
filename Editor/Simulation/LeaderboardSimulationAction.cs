using System;
using System.Collections.Generic;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Leaderboard.Editor {
    internal enum LeaderboardSimulationOperation { Set, Reset, Complete, Revoke, Expire }
    [Serializable]
    internal sealed class LeaderboardSimulationInput {
        public LeaderboardScenario? scenario;
        public LeaderboardSimulationOperation operation;
    }

    internal sealed class LeaderboardSimulationAction : ICoreAction {
        internal const string Id = "leaderboard.simulation.set";
        public ActionDescriptor Descriptor { get; } = new() {
            id = Id, kind = ActionKind.Mutation, headless = true, undo = true,
            description = "Set the Editor scenario, or run a Play mode simulation operation: Set, Reset, Complete, Revoke, Expire",
            sideEffects = "Changes this user's simulated device or the running simulated session"
        };
        internal static void Register(List<ICoreAction> actions) {
            Revision.RegisterContext("leaderboard.simulation", () => LeaderboardFixture.instance.scenario.ToString());
            ProviderRegistry.Register<LeaderboardSimulationInput>(new LeaderboardSimulationAction(), actions);
        }
        private static LeaderboardSimulationInput Parse(string json) {
            var input = ActionInput.Parse<LeaderboardSimulationInput>(json);
            if (input.operation is not LeaderboardSimulationOperation.Set && input.scenario != null) throw new ArgumentException("scenario requires operation Set.");
            return input;
        }
        public ActionPlan Preview(string inputJson) {
            Parse(inputJson);
            return new ActionPlan { actionId = Id, inputJson = inputJson ?? "{}", revision = Revision.Current() };
        }
        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            IssueService.RequireMutation();
            if (plan == null || plan.actionId != Id || plan.revision != expectedRevision || expectedRevision != Revision.Current()) return new ActionResult { status = "stalePlan", errorCode = "stalePlan" };
            var input = Parse(plan.inputJson);
            if (input.operation is LeaderboardSimulationOperation.Set) {
                var device = LeaderboardFixture.instance;
                if (input.scenario == null || input.scenario == device.scenario) return new ActionResult { status = "noOp", message = device.scenario.ToString() };
                Undo.RecordObject(device, "Change Leaderboard simulation");
                device.scenario = input.scenario.Value;
                device.Store();
                return new ActionResult { status = "applied", changed = true, undo = true };
            }
            if (!Application.isPlaying) return new ActionResult { status = "unsupportedMode", errorCode = "unsupportedMode", message = "This operation requires Play mode." };
            if (LeaderboardSimulation.Current == null) return new ActionResult { status = "noOp" };
            switch (input.operation) {
                    case LeaderboardSimulationOperation.Reset: LeaderboardSimulation.Current?.Reset(); break;
                    case LeaderboardSimulationOperation.Complete: LeaderboardSimulation.Current?.CompletePending(); break;
                    case LeaderboardSimulationOperation.Revoke: LeaderboardSimulation.Current?.Revoke(); break;
                    case LeaderboardSimulationOperation.Expire: LeaderboardSdk.Invalidate(true); break;
            }
            return new ActionResult { status = "applied", changed = true };
        }
    }
}