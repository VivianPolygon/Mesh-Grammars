using MeshConcatenation;
using System.Collections.Generic;
using UnityEngine;

public class MeshDefenitions
{
    // Data that defines a upwards facing 1x1 plane with suitible uv map for textures for Unity
    private readonly static Vector3[] sqVerts = new Vector3[4] {new(0,0,0), new(0, 0, 1), new(1, 0, 1), new(1, 0, 0) };
    private readonly static int[] sqTris = new int[6] { 2, 1, 3, 1, 0, 3 };
    private readonly static Vector2[] sqUVs = new Vector2[4] { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
    private readonly static Vector3[] sqNormals = new Vector3[4] { new(0, 1, 0), new(0, 1, 0), new(0, 1, 0), new(0, 1, 0) };
    private readonly static Vector4[] sqTangents = new Vector4[4] { new(1, 0, 0, 0), new(1, 0, 0, 0), new(1, 0, 0, 0), new(1, 0, 0, 0) };


    /// <summary>
    /// Get a upwards-facing Unit square mesh (2D)
    /// </summary>
    public static Mesh Square
    {
        // using the plane data, creates a new Unity mesh instance for use with concatenation and grammars
        get => new Mesh()
        {
            vertices = sqVerts,
            triangles = sqTris,
            uv = sqUVs,
            normals = sqNormals,
            tangents = sqTangents,
        };
    }


    public static Mesh Cube
    {
        get
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh m = obj.GetComponent<MeshFilter>().sharedMesh;
            GameObject.DestroyImmediate(obj);
            return m;
        }
    }

    /// <summary>
    /// Gets a plane, or plane like, surface. Points specified, and a normal is specified.
    /// Points are made into a mesh that displays into the normal direction specified
    /// </summary>
    /// <param name="p1"> point 1 </param>
    /// <param name="p2"> point 2 </param>
    /// <param name="p3"> point 3 </param>
    /// <param name="p4"> point 4 </param>
    /// <param name="faceNormal"> normal of the plane (what direction it is facing) </param>
    /// <returns> generated plane mesh </returns>
    public static Mesh GetPlane(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 faceNormal)
    {
        Vector3 centerPoint = (p1 + p2 + p3 + p4) * 0.25f;
        Vector3[] points = new Vector3[4] { p1, p2, p3, p4 };
        Vector3[] pVecs = new Vector3[4] { (p1 - centerPoint).normalized, (p2 - centerPoint).normalized, (p3 - centerPoint).normalized, (p4 - centerPoint).normalized };
        List<(float, int)> pAngles = new() {
            (Vector3.SignedAngle(pVecs[0], pVecs[1], faceNormal), 1),
            (Vector3.SignedAngle(pVecs[0], pVecs[2], faceNormal), 2),
            (Vector3.SignedAngle(pVecs[0], pVecs[3], faceNormal), 3)};

        // negative angles get wrapped to positive
        for(int i = 0; i < pAngles.Count; i++) { 
            if(pAngles[i].Item1 < 0) {
                pAngles[i] = (pAngles[i].Item1 + 360, pAngles[i].Item2);    
            } 
        }

        //sort
        pAngles.Sort((a, b) => { 
        if(a.Item1 > b.Item1) { return 1; }
        else if (a.Item1 < b.Item1) { return -1; }
        else { return 0; }
        });

        // order verts
        Vector3[] verts = new Vector3[4];
        verts[0] = p1;
        for (int i = 0; i < pAngles.Count; i++) { verts[i + 1] = points[pAngles[i].Item2]; }

        //normals
        Vector3[] normals = new Vector3[4] { faceNormal, faceNormal, faceNormal, faceNormal };

        //tris
        int[] tris = new int[6] { 0, 1, 2,  0, 2, 3 };

        return new()
        {
            vertices = verts,
            triangles = tris,
            uv = sqUVs,
            normals = normals,
            tangents = sqTangents,
        };
    }

}
