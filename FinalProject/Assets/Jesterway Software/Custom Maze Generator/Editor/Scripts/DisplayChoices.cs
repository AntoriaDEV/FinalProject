using UnityEngine;

namespace JesterwaySoftware.CustomMazeGenerator
{
    public class DisplayChoices  // A copy of the current display parameters
    {
        public readonly Vector3 mazePosition_vector3;
        public readonly Vector3 mazeRotation_vector3;
        public readonly float tileSize_floatField;
        public readonly float wallThickness_floatField;
        public readonly float wallHeight_floatField;
        public readonly bool unify_toggle;
        public readonly bool entranceNorth_toggle;
        public readonly bool entranceEast_toggle;
        public readonly bool entranceSouth_toggle;
        public readonly bool entranceWest_toggle;
        public readonly Material wallMaterial_objectField;
        public readonly Material floorMaterial_objectField;
        public readonly bool rotateUVs_toggle;
        public readonly bool scaleUVs_toggle;
        public readonly bool zFighting_toggle;
        public readonly bool inactiveWalls_toggle;
        public readonly bool innerWalls_toggle;

        public DisplayChoices()
        {
            mazePosition_vector3 = CMG_GUI.mazePosition_vector3.value;
            mazeRotation_vector3 = CMG_GUI.mazeRotation_vector3.value;
            tileSize_floatField = CMG_GUI.tileSize_floatField.value;
            wallThickness_floatField = CMG_GUI.wallThickness_floatField.value;
            wallHeight_floatField = CMG_GUI.wallHeight_floatField.value;
            unify_toggle = CMG_GUI.unify_toggle.value;
            entranceNorth_toggle = CMG_GUI.entranceNorth_toggle.value;
            entranceEast_toggle = CMG_GUI.entranceEast_toggle.value;
            entranceSouth_toggle = CMG_GUI.entranceSouth_toggle.value;
            entranceWest_toggle = CMG_GUI.entranceWest_toggle.value;
            wallMaterial_objectField = (Material)CMG_GUI.wallMaterial_objectField.value;
            floorMaterial_objectField = (Material)CMG_GUI.floorMaterial_objectField.value;
            rotateUVs_toggle = CMG_GUI.rotateUVs_toggle.value;
            scaleUVs_toggle = CMG_GUI.scaleUVs_toggle.value;
            zFighting_toggle = CMG_GUI.zFighting_toggle.value;
            inactiveWalls_toggle = CMG_GUI.inactiveWalls_toggle.value;
            innerWalls_toggle = CMG_GUI.innerWalls_toggle.value;
        }
    }
}
