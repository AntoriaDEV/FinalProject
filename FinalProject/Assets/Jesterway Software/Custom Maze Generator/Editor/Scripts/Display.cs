using System.IO;
using UnityEditor;
using UnityEngine;


namespace JesterwaySoftware.CustomMazeGenerator
{
    public class Display : MonoBehaviour
    {
        private static readonly float zFightingDisplacement = 0.0002f;
        private static readonly float decreaseWallLength = zFightingDisplacement * 4;
        private static readonly float innerWallScaleReduction = 0.3f;

        //  Opening entrances
        private static void Entrances(MazeFile givenDeserializedMazeFile, DisplayChoices dc)
        {
            if (dc.entranceNorth_toggle)
            {
                givenDeserializedMazeFile.booleanWallsX[(givenDeserializedMazeFile.gridX / 2) + (givenDeserializedMazeFile.gridX * givenDeserializedMazeFile.gridY)] = true;
            }
            if (dc.entranceEast_toggle)
            {
                givenDeserializedMazeFile.booleanWallsY[(givenDeserializedMazeFile.gridX * (givenDeserializedMazeFile.gridY / 2)) + (givenDeserializedMazeFile.gridY / 2) + givenDeserializedMazeFile.gridX] = true;
            }
            if (dc.entranceSouth_toggle)
            {
                givenDeserializedMazeFile.booleanWallsX[givenDeserializedMazeFile.gridX / 2] = true;
            }
            if (dc.entranceWest_toggle)
            {
                givenDeserializedMazeFile.booleanWallsY[(givenDeserializedMazeFile.gridX * (givenDeserializedMazeFile.gridY / 2)) + (givenDeserializedMazeFile.gridY / 2)] = true;
            }
        }

        
        //  To avoid texture flickering when one end of a wall intersects through a wall of the other orientation.
        private static void ZFightingScaleDecrease(GameObject originalWall)
        {
            originalWall.transform.localScale -= new Vector3(decreaseWallLength, 0f, 0f);
        }


        //  Used only when dc.unify_toggle is false. An overload is defined below.
        //  The orientation number is used to define whether it is a lengthwise x oriented or lengthwise y oriented wall. 0 = x, 1 = y

        //  To remediate all texture flickering of walls in a straight line, like two x walls standing next to each other,
        //  or two y walls standing next to each other, every second wall in the line has its position slightly changed. x walls on the Z axis,
        //  and y walls on the X axis.

        //  Texture flickering from intersecting walls of another orientation is avoided by scaling them all lengthwise by a slight amount. This is happening elsewhere, in the ZFightingScaleDecrease function.

        //  To solve the texture flickering ontop, the difference between two walls of the same orientation is twice as big, and displaced from the walls of the other orientation.
        //  That means some x walls are heightened and their direct neighbors slightly lowered. For y walls, some are left as they are, and their direct neighbors
        //  lowered by the displacement value * 2.
        //  Thus, regardless of which wall intersects with another wall, there is always a height difference of at least the displacementValue. Which only needs to be barely enough to avoid flickering.
        //  At least 0.00015f.
        private static void ZFightingAdjustments(GameObject currentWall, int itemCounterVariable, int rowCounterVariable, byte orientation)
        {
            if (orientation == 0)
            {
                if ((itemCounterVariable % 2) == 0)
                {
                    currentWall.transform.localPosition += new Vector3(0f, -zFightingDisplacement, zFightingDisplacement);
                }
                else
                {
                    currentWall.transform.localPosition += new Vector3(0f, zFightingDisplacement, 0f);
                }
            }
            else if (orientation == 1)
            {
                if ((rowCounterVariable % 2) == 0)
                {
                    currentWall.transform.localPosition += new Vector3(zFightingDisplacement, -zFightingDisplacement * 2, 0f);
                }
            }
        }


        //  This overload gets called when the dc.unify_toggle option is set to true. Since all adjacent walls are unified already,
        //  the only neccessary displacement to take care of is the height of the walls, for places where y and x walls intersect.
        //  Horizontal normal walls remain as they are, their gap walls are lowered by the usual value * 2 or * 3.
        //  Vertical normal walls are lowered by the normal value, their gap walls heightened by the normal value.
        //  Alternation is done because of flickering of two adjacent gapWalls.
        static bool alternate = true;
        private static void ZFightingAdjustments(GameObject currentWall, bool gap, int orientation)
        {
            if (orientation == 0)
            {
                if (gap)
                {
                    if (alternate)
                    {
                        currentWall.transform.localPosition += new Vector3(0, -zFightingDisplacement * 2, zFightingDisplacement);
                    }
                    else
                    {
                        currentWall.transform.localPosition += new Vector3(0, -zFightingDisplacement * 3, -zFightingDisplacement);
                    }
                }
            }
            else if (orientation == 1)
            {
                if (gap)
                {
                    if (alternate)
                    {
                        currentWall.transform.localPosition += new Vector3(zFightingDisplacement, zFightingDisplacement, 0);
                    }
                    else
                    {
                        currentWall.transform.localPosition += new Vector3(-zFightingDisplacement, zFightingDisplacement * 2, 0);
                    }
                }
                else
                {
                    currentWall.transform.localPosition += new Vector3(0, -zFightingDisplacement, 0);
                }
            }
            alternate = !alternate;
        }


        //  Inner walls are useful when you use a partially transparent outer wall material to simulate a hedge.
        private static void InstantiateInnerWall(float scaleReduction, GameObject parentWall, GameObject innerWallsFolder, bool gap)
        {
            GameObject innerWall = Instantiate(parentWall, parentWall.transform, true);
            innerWall.name = parentWall.name + " Inner";
            innerWall.transform.parent = innerWallsFolder.transform;
            innerWall.transform.localScale -= new Vector3(scaleReduction, scaleReduction, scaleReduction);
            if (gap)
            {
                innerWall.SetActive(false);
            }
        }


        //  Orientation 0 = x, 1 = y
        private static void PlaceSingularWalls(byte givenOrientation, bool[] booleanWallsCarved, GameObject givenWall, GameObject givenFolder, GameObject givenInnerFolder, int givenGridX, DisplayChoices dc)
        {
            int itemCounter = 0;
            int rowCounter = 0;
            string orientationLetter = "";

            if (givenOrientation == 0)
            {
                orientationLetter = "X";
            }
            else if (givenOrientation == 1)
            { 
                orientationLetter = "Y";
            }

            foreach (bool item in booleanWallsCarved)  //  Creating all of the walls as copies of one original wall
            {
                if (item && !dc.inactiveWalls_toggle)  //  If there is a gap here and we skip gap walls
                {
                    //
                }
                else
                {
                    string nameString = string.Format("{0}{1}c{2}", orientationLetter, rowCounter, itemCounter);
                    GameObject wall = Instantiate(givenWall, givenFolder.transform, false);
                    wall.name = nameString;

                    wall.transform.localPosition += new Vector3(itemCounter * dc.tileSize_floatField, 0, rowCounter * dc.tileSize_floatField);
                    
                    if (dc.zFighting_toggle)
                    {
                        ZFightingAdjustments(wall, itemCounter, rowCounter, givenOrientation);
                    }
                                        
                    if (dc.innerWalls_toggle)
                    {
                        InstantiateInnerWall(innerWallScaleReduction, wall, givenInnerFolder, item);
                    }

                    if (item)
                    {
                        wall.SetActive(false);
                    }
                }

                itemCounter++;

                if (itemCounter == givenGridX)
                {
                    rowCounter += 1;
                    itemCounter = 0;
                }
            }
            DestroyImmediate(givenWall);  //  Destroying the original x or y wall
        }


        private static void PlaceUnifiedWalls(string orientation, bool[] booleanWallsCarved, GameObject givenWall, GameObject givenFolder, GameObject givenInnerFolder, int givenGridX, int givenGridY, DisplayChoices dc)
        {
            int columnCounter = 0;
            int rowCounter = 0;
            int startCounter = 0;
            bool wallSeen = false;  //  To avoid writing walls when there are gaps at the start of a row, or multiple gaps next to each other.

            if (orientation == "x")
            {
                foreach (bool item in booleanWallsCarved)
                {
                    columnCounter++;

                    if (item == false)  //  If there is a wall supposed to stand here.
                    {
                        if (columnCounter == givenGridX)  //  If it's standing at the rightmost position of that row.
                        {
                            string nameString;

                            if (startCounter == (givenGridX - 1))
                            {
                                nameString = string.Format("X{0}c{1}", rowCounter, startCounter);
                            }
                            else
                            {
                                nameString = string.Format("X{0}c{1}-{2}", rowCounter, startCounter, givenGridX - 1);
                            }

                            GameObject wall = Instantiate(givenWall, givenFolder.transform, false);
                            wall.name = nameString;
                            wall.transform.localPosition += new Vector3(((givenGridX - 1 - startCounter) * dc.tileSize_floatField / 2) + startCounter * dc.tileSize_floatField, 0, rowCounter * dc.tileSize_floatField);

                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wall, false, 0);
                            }

                            wall.transform.localScale += new Vector3((givenGridX - 1 - startCounter) * dc.tileSize_floatField, 0, 0);

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wall, wall.transform.localScale.x, wall.transform.localScale.y, wall.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wall, givenInnerFolder, false);
                            }

                            wallSeen = false;
                        }
                        else
                        {
                            wallSeen = true;
                        }
                    }
                    else  //  If there is a gap at this position.
                    {
                        if (wallSeen)
                        {
                            string nameString;

                            if (startCounter == (columnCounter - 2))
                            {
                                nameString = string.Format("X{0}c{1}", rowCounter, startCounter);
                            }
                            else
                            {
                                nameString = string.Format("X{0}c{1}-{2}", rowCounter, startCounter, columnCounter - 2);
                            }

                            GameObject wall = Instantiate(givenWall, givenFolder.transform, false);
                            wall.name = nameString;
                            wall.transform.localPosition += new Vector3(((columnCounter - 2 - startCounter) * dc.tileSize_floatField / 2) + startCounter * dc.tileSize_floatField, 0, rowCounter * dc.tileSize_floatField);

                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wall, false, 0);
                            }

                            wall.transform.localScale += new Vector3((columnCounter - 2 - startCounter) * dc.tileSize_floatField, 0, 0);

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wall, wall.transform.localScale.x, wall.transform.localScale.y, wall.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wall, givenInnerFolder, false);
                            }

                            wallSeen = false;
                        }

                        if (dc.inactiveWalls_toggle)
                        {
                            string nameStringGap = string.Format("X{0}c{1}", rowCounter, columnCounter - 1);
                            GameObject wallGap = Instantiate(givenWall, givenFolder.transform, false);
                            wallGap.name = nameStringGap;
                            wallGap.transform.localPosition += new Vector3((columnCounter - 1) * dc.tileSize_floatField, 0, rowCounter * dc.tileSize_floatField);

                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wallGap, true, 0);
                            }

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wallGap, wallGap.transform.localScale.x, wallGap.transform.localScale.y, wallGap.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wallGap, givenInnerFolder, true);
                            }

                            wallGap.SetActive(false);
                        }
                    }

                    if (columnCounter == givenGridX)  //  If the gap is at the very end of this row.
                    {
                        rowCounter ++;
                        columnCounter = 0;
                        startCounter = 0;
                    }
                    else
                    {
                        if (!wallSeen)
                        {
                            startCounter = columnCounter;
                        }
                    }
                }
            }
            else if (orientation == "y")
            {
                for (int i = 0; i < booleanWallsCarved.Length; i += givenGridX + 1)
                {
                    rowCounter++;

                    if (booleanWallsCarved[i] == false)  //  If there is a wall supposed to stand here.
                    {
                        if (rowCounter == givenGridY)  //  If it's standing at the topmost position of that column.
                        {
                            string nameString;
                            
                            if (startCounter == i)  //  If the wall is only 1 wall segment long
                            {
                                nameString = string.Format("Y{0}c{1}", rowCounter - 1, columnCounter);
                            }
                            else
                            {
                                nameString = string.Format("Y{0}-{1}c{2}", startCounter / (givenGridX + 1), givenGridY - 1, columnCounter);
                            }
                            
                            GameObject wall = Instantiate(givenWall, givenFolder.transform, false);
                            wall.name = nameString;
                            wall.transform.localPosition += new Vector3(columnCounter * dc.tileSize_floatField, 0, ((givenGridY - 1 - (startCounter / (givenGridX + 1))) * dc.tileSize_floatField / 2) + (startCounter / (givenGridX + 1) * dc.tileSize_floatField));
                            
                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wall, false, 1);
                            }

                            wall.transform.localScale += new Vector3((givenGridY - 1 - (startCounter / (givenGridX + 1))) * dc.tileSize_floatField, 0, 0);

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wall, wall.transform.localScale.x, wall.transform.localScale.y, wall.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wall, givenInnerFolder, false);
                            }

                            wallSeen = false;
                        }
                        else
                        {
                            wallSeen = true;
                        }
                    }
                    else  //  If there is a gap at this position, make a wall from StartCounter up to just before the gap
                    {
                        if (wallSeen)
                        {
                            string nameString;

                            if (startCounter == i - (givenGridX + 1))
                            {
                                nameString = string.Format("Y{0}c{1}", rowCounter - 2, columnCounter);
                            }
                            else
                            {
                                nameString = string.Format("Y{0}-{1}c{2}", startCounter / (givenGridX + 1), rowCounter - 2, columnCounter);
                            }

                            GameObject wall = Instantiate(givenWall, givenFolder.transform, false);
                            wall.name = nameString;
                            wall.transform.localPosition += new Vector3(columnCounter * dc.tileSize_floatField, 0, ((rowCounter - 2 - (startCounter / (givenGridX + 1))) * dc.tileSize_floatField / 2) + (startCounter / (givenGridX + 1) * dc.tileSize_floatField));

                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wall, false, 1);
                            }

                            wall.transform.localScale += new Vector3((rowCounter - 2 - (startCounter / (givenGridX + 1))) * dc.tileSize_floatField, 0, 0);

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wall, wall.transform.localScale.x, wall.transform.localScale.y, wall.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wall, givenInnerFolder, false);
                            }

                            wallSeen = false;
                        }

                        if (dc.inactiveWalls_toggle)
                        {
                            string nameStringGap = string.Format("Y{0}c{1}", rowCounter - 1, columnCounter);
                            GameObject wallGap = Instantiate(givenWall, givenFolder.transform, false);
                            wallGap.name = nameStringGap;
                            wallGap.transform.localPosition += new Vector3(columnCounter * dc.tileSize_floatField, 0, (rowCounter - 1) * dc.tileSize_floatField);

                            if (dc.zFighting_toggle)
                            {
                                ZFightingAdjustments(wallGap, true, 1);
                            }

                            if (dc.scaleUVs_toggle)
                            {
                                ScaleUVs(wallGap, wallGap.transform.localScale.x, wallGap.transform.localScale.y, wallGap.transform.localScale.z, dc.rotateUVs_toggle);
                            }

                            if (dc.innerWalls_toggle)
                            {
                                InstantiateInnerWall(innerWallScaleReduction, wallGap, givenInnerFolder, true);
                            }

                            wallGap.SetActive(false);
                        }
                    }

                    if (rowCounter == givenGridY)  //  If this is at the very top of this column.
                    {
                        if (columnCounter == givenGridX)  //  If this is the very last position, upper right corner, of the y wall grid, end the iteration, else go to next column 
                        {
                            break;
                        }
                        else
                        {
                            columnCounter++;
                            rowCounter = 0;
                            startCounter = columnCounter;
                            i = -(givenGridX + 1);
                            i += columnCounter;
                        }
                    }
                    else
                    {
                        if (!wallSeen)
                        {
                            startCounter = i + givenGridX + 1;
                        }
                    } 
                }
            }
            DestroyImmediate(givenWall);
        }

        //  Will rotate certain faces of the cube, to remediate the upside-down texturing of some faces which occurs with the default UV mapping of a cube.
        public static void RotateUVs(GameObject givenCube)
        {
            Mesh mesh = Mesh.Instantiate(givenCube.GetComponent<MeshFilter>().sharedMesh) as Mesh;  //  Creating a new sharedMesh

            Vector2[] uvs = mesh.uv;

            //  changing the primitive cubes default UV rotations here
            //  top rotation
            uvs[4] = new Vector2(1.00f, 0.00f);
            uvs[5] = new Vector2(0.00f, 0.00f);
            uvs[8] = new Vector2(1.00f, 1.00f);
            uvs[9] = new Vector2(0.00f, 1.00f);

            //  large front side rotation
            uvs[6] = new Vector2(1.00f, 0.00f);
            uvs[7] = new Vector2(0.00f, 0.00f);
            uvs[10] = new Vector2(1.00f, 1.00f);
            uvs[11] = new Vector2(0.00f, 1.00f);

            //  bottom rotation
            uvs[12] = new Vector2(1.00f, 1.00f);
            uvs[13] = new Vector2(1.00f, 0.00f);
            uvs[14] = new Vector2(0.00f, 0.00f);
            uvs[15] = new Vector2(0.00f, 1.00f);

            mesh.uv = uvs;
            mesh.name = "Cube_UVrotated";
            givenCube.GetComponent<MeshFilter>().sharedMesh = mesh;  //  Giving the new and edited sharedMesh to the GameObject
        }


        //  This function will scale the UVs of any face to match its geometry accordingly. This allows texture tiling to be uniform even on differently sized faces.
        //  individual wall length is "wall.transform.localScale.x" which varies from one wall to the other, when using the "unifyAdjacentWalls" option.
        public static void ScaleUVs(GameObject givenCube, float individualWallLength, float individualWallHeight, float individualWallThickness, bool rotateUVsToggle)
        {
            Mesh mesh = Mesh.Instantiate(givenCube.GetComponent<MeshFilter>().sharedMesh) as Mesh;  //  Creating a new sharedMesh

            Vector2[] uvs = mesh.uv;

            float uvTileSize = 1.00f;  //  The dimension of a UV tile. With Unitys primitive cube it is 1.00f
            float newScale;
            float adjustmentValue;

            //  The following 3 faces are already by default rotated as they should be.
            //  0, 1, 2, 3
            //  16, 17, 18, 19
            //  20, 21, 22, 23

            //  Therefore, the UV scaling done to them is obviously independent from the "rotateUVs" option.
            //  The faces that actually need custom scaling are handled by an if/else.


            //  large back side face, adjusting for wallLength
            newScale = uvTileSize * individualWallLength; //  This gives either a value above or below uvTileSize
            adjustmentValue = newScale - uvTileSize;  //  float by which the distance between two opposing UVs should be scaled. Either positive or negative number.

            uvs[1] = new Vector2(uvs[1].x + adjustmentValue, uvs[1].y);
            uvs[3] = new Vector2(uvs[3].x + adjustmentValue, uvs[3].y);


            //  large back side face, adjusting for wallHeight
            newScale = uvTileSize * individualWallHeight;
            adjustmentValue = newScale - uvTileSize;

            uvs[2] = new Vector2(uvs[2].x, uvs[2].y + adjustmentValue);
            uvs[3] = new Vector2(uvs[3].x, uvs[3].y + adjustmentValue);


            //  thin left side face, adjusting for wallHeight
            newScale = uvTileSize * individualWallHeight;
            adjustmentValue = newScale - uvTileSize;

            uvs[17] = new Vector2(uvs[17].x, uvs[17].y + adjustmentValue);
            uvs[18] = new Vector2(uvs[18].x, uvs[18].y + adjustmentValue);


            //  thin left side face, adjusting for wallThickness
            newScale = uvTileSize * individualWallThickness;
            adjustmentValue = newScale - uvTileSize;

            uvs[18] = new Vector2(uvs[18].x + adjustmentValue, uvs[18].y);
            uvs[19] = new Vector2(uvs[19].x + adjustmentValue, uvs[19].y);


            //  thin right side face, adjusting for wallThickness
            newScale = uvTileSize * individualWallThickness;
            adjustmentValue = newScale - uvTileSize;

            uvs[22] = new Vector2(uvs[22].x + adjustmentValue, uvs[22].y);
            uvs[23] = new Vector2(uvs[23].x + adjustmentValue, uvs[23].y);


            //  thin right side face, adjusting for wallHeight
            newScale = uvTileSize * individualWallHeight;
            adjustmentValue = newScale - uvTileSize;

            uvs[21] = new Vector2(uvs[21].x, uvs[21].y + adjustmentValue);
            uvs[22] = new Vector2(uvs[22].x, uvs[22].y + adjustmentValue);



            //  From hereon follow faces that are actually different depending on whether the rotateUVs option is checked, and therefore need different UV scaling.
            //  This is the option if the user wants to work with the default rotation of a primitive cubes UV faces, but nonetheless adjust the UV faces scalings. It's like saying: !rotateUVs && scaleUVs
            if (!rotateUVsToggle)
            {
                //  top face, adjusting for wallThickness
                newScale = uvTileSize * individualWallThickness;
                adjustmentValue = newScale - uvTileSize;

                uvs[4] = new Vector2(uvs[4].x, uvs[4].y + adjustmentValue);
                uvs[5] = new Vector2(uvs[5].x, uvs[5].y + adjustmentValue);


                //  top face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[5] = new Vector2(uvs[5].x + adjustmentValue, uvs[5].y);
                uvs[9] = new Vector2(uvs[9].x + adjustmentValue, uvs[9].y);


                //  large front side face, adjusting for wallHeight
                newScale = uvTileSize * individualWallHeight;
                adjustmentValue = newScale - uvTileSize;

                uvs[6] = new Vector2(uvs[6].x, uvs[6].y + adjustmentValue);
                uvs[7] = new Vector2(uvs[7].x, uvs[7].y + adjustmentValue);


                //  large front side face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[7] = new Vector2(uvs[7].x + adjustmentValue, uvs[7].y);
                uvs[11] = new Vector2(uvs[11].x + adjustmentValue, uvs[11].y);


                //  bottom face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[14] = new Vector2(uvs[14].x + adjustmentValue, uvs[14].y);
                uvs[15] = new Vector2(uvs[15].x + adjustmentValue, uvs[15].y);


                //  bottom face, adjusting for wallThickness
                newScale = uvTileSize * individualWallThickness;
                adjustmentValue = newScale - uvTileSize;

                uvs[13] = new Vector2(uvs[13].x, uvs[13].y + adjustmentValue);
                uvs[14] = new Vector2(uvs[14].x, uvs[14].y + adjustmentValue);


                mesh.name = "Cube_UVscaled";
            }
            else
            {
                //  top face, adjusting for wallThickness
                newScale = uvTileSize * individualWallThickness;
                adjustmentValue = newScale - uvTileSize;

                uvs[8] = new Vector2(uvs[8].x, uvs[8].y + adjustmentValue);
                uvs[9] = new Vector2(uvs[9].x, uvs[9].y + adjustmentValue);


                //  top face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[4] = new Vector2(uvs[4].x + adjustmentValue, uvs[4].y);
                uvs[8] = new Vector2(uvs[8].x + adjustmentValue, uvs[8].y);


                //  large front side face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[6] = new Vector2(uvs[6].x + adjustmentValue, uvs[6].y);
                uvs[10] = new Vector2(uvs[10].x + adjustmentValue, uvs[10].y);


                //  large front side face, adjusting for wallHeight
                newScale = uvTileSize * individualWallHeight;
                adjustmentValue = newScale - uvTileSize;

                uvs[10] = new Vector2(uvs[10].x, uvs[10].y + adjustmentValue);
                uvs[11] = new Vector2(uvs[11].x, uvs[11].y + adjustmentValue);


                //  bottom face, adjusting for wallThickness
                newScale = uvTileSize * individualWallThickness;
                adjustmentValue = newScale - uvTileSize;

                uvs[12] = new Vector2(uvs[12].x, uvs[12].y + adjustmentValue);
                uvs[15] = new Vector2(uvs[15].x, uvs[15].y + adjustmentValue);


                //  bottom face, adjusting for wallLength
                newScale = uvTileSize * individualWallLength;
                adjustmentValue = newScale - uvTileSize;

                uvs[12] = new Vector2(uvs[12].x + adjustmentValue, uvs[12].y);
                uvs[13] = new Vector2(uvs[13].x + adjustmentValue, uvs[13].y);


                mesh.name = "Cube_UVrotatedscaled";
            }
            mesh.uv = uvs;
            givenCube.GetComponent<MeshFilter>().sharedMesh = mesh;  //  Giving the new and edited sharedMesh to the GameObject
        }



        public static void DisplayMazeFile(DisplayChoices dc)
        {
            string chosenPathReading = EditorUtility.OpenFilePanel("Select a MazeFile", "", "xml");

            if (chosenPathReading.Length > 0)
            {   
                MazeFile deserializedMazeFile = Serialization.DeSerializeFile(chosenPathReading);

                Entrances(deserializedMazeFile, dc);
                
                float wallLength = dc.tileSize_floatField + dc.wallThickness_floatField;
                float fieldWidth = (deserializedMazeFile.gridX * dc.tileSize_floatField) + dc.wallThickness_floatField;
                float fieldLength = (deserializedMazeFile.gridY * dc.tileSize_floatField) + dc.wallThickness_floatField;
                float[] fieldSize = new float[3];
                fieldSize[0] = fieldWidth;
                fieldSize[1] = dc.wallHeight_floatField / 30f;
                fieldSize[2] = fieldLength;
                Vector3 fieldSizeVector3 = new Vector3(fieldSize[0], fieldSize[1], fieldSize[2]);

                GameObject mazeParent = new GameObject(Path.GetFileNameWithoutExtension(chosenPathReading));
                mazeParent.transform.position = dc.mazePosition_vector3;
                mazeParent.transform.Rotate(dc.mazeRotation_vector3);

                GameObject mazeFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mazeFloor.transform.localScale = fieldSizeVector3;
                mazeFloor.transform.parent = mazeParent.transform;
                mazeFloor.name = "mazeFloor";
                mazeFloor.transform.SetPositionAndRotation(mazeParent.transform.position, mazeParent.transform.rotation);
                mazeFloor.isStatic = true;

                if (dc.rotateUVs_toggle)
                {
                    RotateUVs(mazeFloor);
                }

                //  The floor will have its UV scale adjusted aswell.
                if (dc.scaleUVs_toggle)
                {
                    ScaleUVs(mazeFloor, mazeFloor.transform.localScale.x, mazeFloor.transform.localScale.y, mazeFloor.transform.localScale.z, dc.rotateUVs_toggle);
                }

                if (dc.floorMaterial_objectField != null)
                {
                    var floorRenderer = mazeFloor.GetComponent<Renderer>();
                    floorRenderer.material = dc.floorMaterial_objectField;
                }

                GameObject xWallsFolder = new GameObject("X Walls");
                xWallsFolder.transform.SetParent(mazeParent.transform, false);
                GameObject yWallsFolder = new GameObject("Y Walls");
                yWallsFolder.transform.SetParent(mazeParent.transform, false);

                GameObject innerXWallsFolder = new GameObject("inner X Walls");
                innerXWallsFolder.transform.SetParent(xWallsFolder.transform, false);
                GameObject innerYWallsFolder = new GameObject("inner Y Walls");
                innerYWallsFolder.transform.SetParent(yWallsFolder.transform, false);

                GameObject xWall = GameObject.CreatePrimitive(PrimitiveType.Cube);  //  creating one lengthwise x oriented wall

                //  Placing one original x wall at the 0:0 location
                xWall.transform.SetParent(mazeParent.transform, false);
                xWall.transform.localScale = new Vector3(wallLength, dc.wallHeight_floatField, dc.wallThickness_floatField);
                xWall.transform.localPosition = new Vector3((wallLength / 2) - (mazeFloor.transform.localScale.x / 2), (xWall.transform.localScale.y / 2f) + (mazeFloor.transform.localScale.y / 2), (dc.wallThickness_floatField / 2) - (mazeFloor.transform.localScale.z / 2));
                xWall.isStatic = true;

                //  Placing one original y wall at the 0:0 location
                GameObject yWall = Instantiate(xWall);
                yWall.transform.Rotate(0f, -90f, 0f);
                yWall.transform.localPosition = new Vector3((dc.wallThickness_floatField / 2) - (mazeFloor.transform.localScale.x / 2), (yWall.transform.localScale.y / 2f) + (mazeFloor.transform.localScale.y / 2), (wallLength / 2) - (mazeFloor.transform.localScale.z / 2));

                if (dc.zFighting_toggle)
                {
                    ZFightingScaleDecrease(xWall);
                    ZFightingScaleDecrease(yWall);
                }

                if (dc.rotateUVs_toggle)
                {
                    RotateUVs(xWall);
                    RotateUVs(yWall);
                }

                if (dc.wallMaterial_objectField != null)
                {
                    var wallRendererX = xWall.GetComponent<Renderer>();
                    wallRendererX.material = dc.wallMaterial_objectField;

                    var wallRendererY = yWall.GetComponent<Renderer>();
                    wallRendererY.material = dc.wallMaterial_objectField;
                }

                if (!dc.unify_toggle) //  Here the regular method of creating all of the walls
                {
                    if (dc.scaleUVs_toggle)  //  When dc.unify_toggle is unchecked, the ScaleUVs function can be called here, once, instead of calling it for every single wall during positioning
                    {
                        ScaleUVs(xWall, xWall.transform.localScale.x, xWall.transform.localScale.y, xWall.transform.localScale.z, dc.rotateUVs_toggle);
                        ScaleUVs(yWall, yWall.transform.localScale.x, yWall.transform.localScale.y, yWall.transform.localScale.z, dc.rotateUVs_toggle);
                    }

                    PlaceSingularWalls(0, deserializedMazeFile.booleanWallsX, xWall, xWallsFolder, innerXWallsFolder, deserializedMazeFile.gridX, dc);
                    PlaceSingularWalls(1, deserializedMazeFile.booleanWallsY, yWall, yWallsFolder, innerYWallsFolder, deserializedMazeFile.gridX + 1, dc);
                }
                else if (dc.unify_toggle)
                {
                    PlaceUnifiedWalls("x", deserializedMazeFile.booleanWallsX, xWall, xWallsFolder, innerXWallsFolder, deserializedMazeFile.gridX, deserializedMazeFile.gridY, dc);
                    PlaceUnifiedWalls("y", deserializedMazeFile.booleanWallsY, yWall, yWallsFolder, innerYWallsFolder, deserializedMazeFile.gridX, deserializedMazeFile.gridY, dc);
                }

                if (!dc.innerWalls_toggle)
                {
                    DestroyImmediate(innerXWallsFolder);
                    DestroyImmediate(innerYWallsFolder);
                }
            }
        }
    }
}