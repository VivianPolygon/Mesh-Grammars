using System;
using System.Collections.Generic;
using UnityEngine;

public class Formats2D
{

    public interface IGrammar2D
    {
        public Grammar2DData Grammar2DData { get; }
        public List<Grammar2DData> SplitFunctionX(List<int> splits)
        {
            return default;
        }

        public List<Grammar2DData> SplitFunctionY(List<int> splits)
        {
            return default;
        }


    }


    public struct Grammar2DData
    {
        public int fillID;
        public Zone2D area;
        public List<int> SplitGrammerIDSequence;
    }

    public class Grammer2DAttribute : Attribute
    {
        public readonly char SetID;
        public readonly int GrammarID;
        public Grammer2DAttribute(char setID, int grammarID)
        {
            SetID = setID;
            GrammarID = grammarID;
        }
    }

    [Grammer2D('A', 1)]
    public class TestGrammar: IGrammar2D
    {
        public Grammar2DData Grammar2DData { get; }

    }

    public class TestExternal
    {
        public void Test()
        {
            TestGrammar g = new();
            List<Grammar2DData> subGrammars = (g as IGrammar2D).SplitFunctionX(new List<int>() { 1, 1, 1 });
        }
    }
    
    public struct Zone2D
    {
        public Vector2Int minCoord; public Vector2Int maxCoord;
        public int Width { get { return maxCoord.x - minCoord.x + 1; } }
        public int Height { get { return maxCoord.y - minCoord.y + 1; } }

        public void Validate()
        {
            // ensures minimum and maximum coordinates are infact properly set
            if(minCoord.x > maxCoord.x) { (minCoord.x, maxCoord.x) = (maxCoord.x, minCoord.x); }
            if(minCoord.y > maxCoord.y) { (minCoord.y, maxCoord.y) = (maxCoord.y, minCoord.y); }
        }
    }


}
