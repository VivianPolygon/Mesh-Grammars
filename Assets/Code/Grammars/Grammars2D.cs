using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Grammars2D : MonoBehaviour
{
    [SerializeField] private Material _baseMat;
    [SerializeField] private StartSymbol _startSymbol;
    private enum StartSymbol { N, M }

    private void Start()
    {
        //tests, use debugger and look at memory
        Grammar2DAlpha g = new();
        char startSymbol = default;
        Grammar2DAlpha.Box2D scope = default;
        switch (_startSymbol)
        {
            case StartSymbol.N:
                startSymbol = 'N';
                scope = new() { Dimensions = Vector2Int.one * 4, Position = Vector2Int.zero };
                break;
            case StartSymbol.M:
                startSymbol = 'M';
                scope = new() { Dimensions = new Vector2Int(8, 4), Position = Vector2Int.zero };
                break;
            default:
                startSymbol = 'N';
                scope = new() { Dimensions = Vector2Int.one * 4, Position = Vector2Int.zero };
                break;
        }

        List<Grammar2DAlpha.Box2D> boxResults = new();
        boxResults = g.Convert(startSymbol, scope);
        //create visualizations
        for(int i = 0; i < boxResults.Count; i++) { ConstructViz(boxResults[i], i * 0f, $"Box (Index {i})"); }

    }

    private GameObject ConstructViz(Grammar2DAlpha.Box2D box, float y, string objName = "box")
    {
        //adjust square mesh to fit box2D specification
        Mesh mesh = MeshDefenitions.Square;
        Vector3[] boxVerts = new Vector3[4] {
            new Vector3(box.Position.x, y, box.Position.y),
            new Vector3(box.Position.x + box.Dimensions.x, y, box.Position.y),
            new Vector3(box.Position.x + box.Dimensions.x, y, box.Position.y + box.Dimensions.y),      
            new Vector3(box.Position.x, y, box.Position.y + box.Dimensions.y)
        };
        mesh.vertices = boxVerts;

        Material mat = Instantiate(_baseMat);
        if (box.Color == null)
        {
            mat.color = Color.magenta;
            Debug.LogWarning("Attempted to visualize a non-terminal box, displaying as magenta");
        }
        else { mat.color = (Color)box.Color; }

        GameObject outputObj = new();
        outputObj.name = objName;
        outputObj.AddComponent<MeshFilter>().mesh = mesh;
        outputObj.AddComponent<MeshRenderer>().material = mat;
        return outputObj;
    }


    public class Grammar2DAlpha
    {
        // dictionary for symbol conversion
        private readonly Dictionary<char, SplitData> _symbols = new()
        {
            //Top Level
            { 'N', new SplitData(){SplitChildren = new (char, int)[2]{ ('A', 1), ('B', 3) }, SplitAxis = SplitData.Axis.X } }, // 4x4 scope
            { 'M', new SplitData(){SplitChildren = new (char, int)[] { ('N', 4), ('A', 4) }, SplitAxis = SplitData.Axis.X } }, // 8x4 scope
            //Intermediate
            { 'A', new SplitData(){SplitChildren = new (char, int)[2]{ ('C', 2), ('D', 2) }, SplitAxis = SplitData.Axis.Y } },
            { 'B', new SplitData(){SplitChildren = new (char, int)[3]{ ('E', 1), ('F', 2), ('G', 1) }, SplitAxis = SplitData.Axis.Y } },
            //Terminal
            { 'C', new SplitData(){SplitChildren = new(char, int)[]{('1', 0)} } },
            { 'D', new SplitData(){SplitChildren = new(char, int)[]{('2', 0)} } },
            { 'E', new SplitData(){SplitChildren = new(char, int)[]{('3', 0)} } },
            { 'F', new SplitData(){SplitChildren = new(char, int)[]{('4', 0)} } },
            { 'G', new SplitData(){SplitChildren = new(char, int)[]{('5', 0)} } },
        };

        // dictionary for converting terminal symbols to "concrete" colors
        private readonly Dictionary<char, Color> _colorMap = new()
        {
            { '1', Color.white },
            { '2', Color.blue },
            { '3', Color.green },
            { '4', Color.yellow },
            { '5', Color.cyan },
        };


        public List<Box2D> Convert(char startingSymbol, Box2D box)
        {
            //process splits
            box.SplitData = _symbols[startingSymbol]; //put the starting symbols split in the box
            return ProcessSymbol(box); 

            List<Box2D> ProcessSymbol(Box2D splittingBox)
            {
                List<Box2D> boxes = new();
                if(splittingBox.SplitData == null) { return boxes; }
                SplitData split = (SplitData)splittingBox.SplitData;
                    bool isX = split.SplitAxis == SplitData.Axis.X;
                Vector2Int unitVec = isX ? Vector2Int.right : Vector2Int.up;
                //first we sum absolute units, then we move sequentially. 
                float absoluteTotal = 0;
                float relativeTotal = 0;
                for (int i = 0; i < split.SplitChildren.Length; i++) { 
                    if(split.SplitChildren[i].Item2 > 0) {
                        absoluteTotal += split.SplitChildren[i].Item2; // adds absolute unit
                    }
                    else { 
                        relativeTotal -= split.SplitChildren[i].Item2;
                    } }
                float relativeTotalSpace = isX ? splittingBox.Dimensions.x - absoluteTotal : splittingBox.Dimensions.y - absoluteTotal;
                //we know the totals for absolute boxes and relative boxes. We can now procede sequentially
                int positioningOffset = 0;
                for(int i = 0; i < split.SplitChildren.Length; i++) {
                    Box2D box;
                    //check if terminal
                    if (_colorMap.ContainsKey(split.SplitChildren[i].Item1))
                    {
                        //terminal
                        box = splittingBox; //preserves size and position
                        box.Color = _colorMap[split.SplitChildren[i].Item1]; //write concrete color
                        box.SplitData = null;
                        boxes.Add(box);
                        continue;
                    }

                    if (split.SplitChildren[i].Item2 > 0) { 
                        box.Position = splittingBox.Position + unitVec * positioningOffset;
                        box.Dimensions = splittingBox.Dimensions;
                        if (isX) { box.Dimensions.x = split.SplitChildren[i].Item2; }
                        else { box.Dimensions.y = split.SplitChildren[i].Item2; }
                        positioningOffset += split.SplitChildren[i].Item2;
                        box.SplitData = _symbols[split.SplitChildren[i].Item1];
                        box.Color = null;
                        boxes.Add(box);
                        continue;
                    }
                    else if (split.SplitChildren[i].Item2 < 0)
                    {
                        box.Position = unitVec * positioningOffset;
                        box.Dimensions = splittingBox.Dimensions;
                        if (isX) { box.Dimensions.x = Mathf.RoundToInt(relativeTotalSpace / (float)(-split.SplitChildren[i].Item2)); }
                        else { box.Dimensions.y = Mathf.RoundToInt(relativeTotalSpace / (float)(-split.SplitChildren[i].Item2)); }
                        positioningOffset += Mathf.RoundToInt(relativeTotalSpace / (float)(-split.SplitChildren[i].Item2));
                        box.SplitData = _symbols[split.SplitChildren[i].Item1];
                        box.Color = null;
                        boxes.Add(box);
                        continue;
                    }
                }

                List<Box2D> terminalBoxes = new();
                for(int i = 0; i < boxes.Count; i++) {
                    if (boxes[i].Color != null) { terminalBoxes.Add(boxes[i]); }
                    else {
                        terminalBoxes.AddRange(ProcessSymbol(boxes[i]));
                    }
                }

                return terminalBoxes;

            }
        }


        public struct Box2D
        {
            public Vector2Int Dimensions;
            public Color? Color;
            public Vector2Int Position; //lowest coord of the box

            public SplitData? SplitData;
        }

        public struct SplitData
        {
            public (char, int)[] SplitChildren;
            public Axis SplitAxis; 

            public enum Axis { X, Y }
        }

    }




}
