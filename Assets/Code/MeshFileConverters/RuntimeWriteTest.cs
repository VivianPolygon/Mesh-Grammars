using UnityEngine;

public class RuntimeWriteTest : MonoBehaviour
{
    void Start()
    {
        Mesh testMesh = MeshDefenitions.Cube;
        GetComponent<MeshFilter>().mesh = testMesh;
        OBJConverter converter = new();
        string fileText = converter.ConstructFileText(testMesh);
        ((IMeshFileConverter)converter).SaveFile(fileText);
    }

}
