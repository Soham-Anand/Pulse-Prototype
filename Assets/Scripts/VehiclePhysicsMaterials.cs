using UnityEngine;

// Contact properties for car-vs-world collisions, shared by the editor setup
// (which saves them as assets) and the play-mode collision tests.
// Both use Minimum combine, so the lower of the two values always applies:
// low friction lets the car scrape along a barrier instead of sticking to it, and
// near-zero bounce makes impacts absorb energy the way crumpling bodywork does.
public static class VehiclePhysicsMaterials
{
    public const string CarBodyName = "CarBody";
    public const string BarrierName = "Barrier";

    public static PhysicsMaterial CreateCarBody() => Create(CarBodyName, 0.30f, 0.35f, 0.05f);
    public static PhysicsMaterial CreateBarrier() => Create(BarrierName, 0.20f, 0.30f, 0.05f);

    static PhysicsMaterial Create(string name, float dynamicFriction, float staticFriction, float bounce)
    {
        return new PhysicsMaterial(name)
        {
            dynamicFriction = dynamicFriction,
            staticFriction = staticFriction,
            bounciness = bounce,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
    }
}
