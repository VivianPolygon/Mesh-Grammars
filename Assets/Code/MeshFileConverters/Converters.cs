using UnityEngine;
using System.IO;


public interface IMeshFileConverter
{
    public string ConstructFileText(Mesh mesh);

    //Lazy Testing setup for files. Fixed file it overwrites that has to exist for this to work
    private const string TESTFILEPATH = "C:\\Users\\vivia\\Downloads\\TestFile_OBJExporter.obj";
    public void SaveFile(string fileText)
    {
        if (File.Exists(TESTFILEPATH)) { File.WriteAllText(TESTFILEPATH, fileText); }
        else { Debug.LogError("No File at Path"); }
    }
}



public class OBJConverter: IMeshFileConverter
{
    public string ConstructFileText(Mesh mesh)
    {
        string output = "";

        AppendVerts();
        AppendFaces();

        return output;

        // functions for specific elements

        void AppendVerts()
        {
            output += "#Verticies:\n";
            for(int i = 0; i < mesh.vertices.Length; i++) 
            {
                Vector3 vert = mesh.vertices[i];
                output += $"v {vert.x.ToString()} {vert.y.ToString()} {vert.z.ToString()} 1.0 \n"; 
            } 
            output += "\n";
        }

        void AppendFaces()
        {
            output += "#Faces:\n";
            for (int i = 0; i < mesh.triangles.Length; i+=3)
            {
                //gets indicies for each face. The OBJ format starts indexing at 1 instead of 0, so we offset
                output += $"f {(mesh.triangles[i]+1)} {(mesh.triangles[i+1]+1)} {(mesh.triangles[i+2]+1)}\n";
            }
            output += "\n";
        }

    }
}
