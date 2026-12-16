namespace AJut.Core.UnitTests.TypeManagement
{
    using System;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What <see cref="TypeIdRegistrar.RegisterTypeId(string, Type)"/> reports back. The registry is process-wide and
    /// the first registration for an id wins, so each test uses an id no other test registers.
    /// </summary>
    [TestClass]
    public class TypeIdRegistrarTests
    {
        private const string kFreshId = "test-registrar-fresh";
        private const string kReregisteredId = "test-registrar-reregistered";
        private const string kContestedId = "test-registrar-contested";

        public class RegistrarProbeFirst { }
        public class RegistrarProbeSecond { }

        [TestMethod]
        public void RegisterTypeId_UnusedId_ReturnsTrue ()
        {
            Assert.IsTrue(TypeIdRegistrar.RegisterTypeId<RegistrarProbeFirst>(kFreshId));
            Assert.IsTrue(TypeIdRegistrar.TryGetType(kFreshId, out Type registered));
            Assert.AreEqual(typeof(RegistrarProbeFirst), registered);
        }

        [TestMethod]
        public void RegisterTypeId_SameTypeAgain_ReturnsTrue ()
        {
            TypeIdRegistrar.RegisterTypeId<RegistrarProbeFirst>(kReregisteredId);
            Assert.IsTrue(
                TypeIdRegistrar.RegisterTypeId<RegistrarProbeFirst>(kReregisteredId),
                "Registering the type that already holds the id should report that the id maps to it"
            );
        }

        [TestMethod]
        public void RegisterTypeId_IdHeldByADifferentType_ReturnsFalse_AndTheFirstTypeKeepsTheId ()
        {
            TypeIdRegistrar.RegisterTypeId<RegistrarProbeFirst>(kContestedId);
            Assert.IsFalse(
                TypeIdRegistrar.RegisterTypeId<RegistrarProbeSecond>(kContestedId),
                "The id is held by a different type, so the second registration did not take and should say so"
            );

            Assert.IsTrue(TypeIdRegistrar.TryGetType(kContestedId, out Type registered));
            Assert.AreEqual(typeof(RegistrarProbeFirst), registered);
        }
    }
}
