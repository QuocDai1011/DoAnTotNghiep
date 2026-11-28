using System;
using System.Text.RegularExpressions;
using MushroomHollow.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MushroomHollow.Tests.EditMode
{
    public class EventBusTests
    {
        private readonly struct TestEvent : IEvent
        {
            public readonly int Value;
            public TestEvent(int value) => Value = value;
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown() => EventBus.ClearAll();

        [Test]
        public void Publish_DeliversToSubscriber()
        {
            int received = 0;
            EventBus.Subscribe<TestEvent>(e => received = e.Value);
            EventBus.Publish(new TestEvent(7));
            Assert.AreEqual(7, received);
        }

        [Test]
        public void Unsubscribe_StopsDelivery()
        {
            int calls = 0;
            Action<TestEvent> handler = _ => calls++;
            EventBus.Subscribe(handler);
            EventBus.Unsubscribe(handler);
            EventBus.Publish(new TestEvent(1));
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void SubscribeTwice_IsIgnored()
        {
            int calls = 0;
            Action<TestEvent> handler = _ => calls++;
            EventBus.Subscribe(handler);
            EventBus.Subscribe(handler);
            EventBus.Publish(new TestEvent(1));
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, EventBus.SubscriberCount<TestEvent>());
        }

        [Test]
        public void UnsubscribeDuringPublish_IsSafe()
        {
            int secondCalls = 0;
            Action<TestEvent> first = null;
            first = _ => EventBus.Unsubscribe(first);
            EventBus.Subscribe(first);
            EventBus.Subscribe<TestEvent>(_ => secondCalls++);

            EventBus.Publish(new TestEvent(1));
            EventBus.Publish(new TestEvent(2));

            Assert.AreEqual(2, secondCalls);
            Assert.AreEqual(1, EventBus.SubscriberCount<TestEvent>());
        }

        [Test]
        public void ThrowingHandler_DoesNotBlockOthers()
        {
            int calls = 0;
            EventBus.Subscribe<TestEvent>(_ => throw new InvalidOperationException("boom"));
            EventBus.Subscribe<TestEvent>(_ => calls++);

            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            EventBus.Publish(new TestEvent(1));

            Assert.AreEqual(1, calls);
        }

        [Test]
        public void ClearAll_RemovesEverything()
        {
            EventBus.Subscribe<TestEvent>(_ => { });
            EventBus.ClearAll();
            Assert.AreEqual(0, EventBus.SubscriberCount<TestEvent>());
        }
    }
}
