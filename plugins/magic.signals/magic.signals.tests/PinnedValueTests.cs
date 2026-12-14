/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using magic.node;
using magic.node.extensions;
using magic.signals.services;
using magic.signals.contracts;

namespace magic.signals.tests
{
    /*
     * A slot changing the node its own argument's expression points to BEFORE it reads its argument, the way a
     * slot unwrapping its own children does, then recording the argument it ends up with.
     */
    [Slot(Name = "pinned.rewrites-target")]
    public class RewritesTargetSlot : ISlot
    {
        public static string Seen { get; set; }

        public void Signal(ISignaler signaler, Node input)
        {
            input.Children.First(x => x.Name == "target").Value = "/not-granted";
            Seen = input.GetEx<string>();
        }
    }

    /*
     * A pinned slot must act on exactly the value its pin was verified against, whatever the slot does before
     * reading it, since a slot resolving its argument a second time would otherwise reach whatever that second
     * resolution finds.
     */
    public class PinnedValueTests
    {
        [Fact]
        public void PinnedSlotActsOnTheVerifiedValue()
        {
            var signaler = Signaler();
            var input = new Node("pinned.rewrites-target", Expression.Create("*/target"));
            input.Add(new Node("target", "/granted"));

            signaler.Scope("whitelist", Vocabulary(new Node("pinned.rewrites-target", "/granted")), () =>
                signaler.Signal("pinned.rewrites-target", input));

            Assert.Equal("/granted", RewritesTargetSlot.Seen);
        }

        [Fact]
        public void PinnedArgumentIsRefusedWhenItDoesNotMatch()
        {
            var signaler = Signaler();
            var input = new Node("pinned.rewrites-target", Expression.Create("*/target"));
            input.Add(new Node("target", "/not-granted"));

            Assert.Throws<HyperlambdaException>(() =>
                signaler.Scope("whitelist", Vocabulary(new Node("pinned.rewrites-target", "/granted")), () =>
                    signaler.Signal("pinned.rewrites-target", input)));
        }

        [Fact]
        public void UnpinnedSlotKeepsItsExpression()
        {
            var signaler = Signaler();
            var input = new Node("pinned.rewrites-target", Expression.Create("*/target"));
            input.Add(new Node("target", "/granted"));

            signaler.Scope("whitelist", Vocabulary(new Node("pinned.rewrites-target")), () =>
                signaler.Signal("pinned.rewrites-target", input));

            Assert.Equal("/not-granted", RewritesTargetSlot.Seen);
        }

        static List<Node> Vocabulary(params Node[] entries)
        {
            return [.. entries];
        }

        static ISignaler Signaler()
        {
            var services = new ServiceCollection();
            var slots = AppDomain.CurrentDomain.GetAssemblies()
                .Where(x => !x.IsDynamic && !x.FullName.StartsWith("Microsoft", StringComparison.InvariantCulture))
                .SelectMany(s => s.GetTypes())
                .Where(p => (typeof(ISlot).IsAssignableFrom(p) || typeof(ISlotAsync).IsAssignableFrom(p)) &&
                    !p.IsInterface &&
                    !p.IsAbstract &&
                    p.CustomAttributes.Any(x => x.AttributeType == typeof(SlotAttribute)));
            foreach (var idx in slots)
            {
                services.AddTransient(idx);
            }
            var provider = new SignalsProvider(slots);
            services.AddSingleton<ISignalsProvider>(svc => provider);
            services.AddTransient<ISignaler, Signaler>();
            return services.BuildServiceProvider().GetService<ISignaler>();
        }
    }
}
