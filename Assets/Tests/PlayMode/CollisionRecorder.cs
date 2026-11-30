using System.Collections.Generic;
using UnityEngine;

// Test helper attached to the car: records every solid contact with something that
// isn't a driving surface (barriers, walls, stray objects).
public class CollisionRecorder : MonoBehaviour
{
    public struct Contact
    {
        public string name;
        public Vector3 point;
        public float impulse;
        public float time;
    }

    public readonly List<Contact> contacts = new List<Contact>();
    public float maxImpulse;

    void OnCollisionEnter(Collision c) => Record(c);
    void OnCollisionStay(Collision c) => Record(c);

    void Record(Collision c)
    {
        if (c.collider.GetComponentInParent<TrackSurface>() != null) return;
        float impulse = c.impulse.magnitude;
        maxImpulse = Mathf.Max(maxImpulse, impulse);
        if (contacts.Count < 2000)
        {
            contacts.Add(new Contact
            {
                name = c.collider.name,
                point = c.contactCount > 0 ? c.GetContact(0).point : transform.position,
                impulse = impulse,
                time = Time.time
            });
        }
    }
}
