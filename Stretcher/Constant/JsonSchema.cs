using Newtonsoft.Json.Schema;

namespace Stretcher.Constant;

/// <summary>
///     Contains the JSON schema definition for the Stretcher configuration.
/// </summary>
public static class JsonSchema
{
  /// <summary>
  ///     JSON schema for validating the Stretcher configuration.
  ///     Ensures that the configuration adheres to the defined structure and constraints.
  /// </summary>
  public static readonly JSchema StretcherConfigSchema = JSchema.Parse("""
                                                                       {
                                                                         "$schema": "https://json-schema.org/draft/2020-12/schema",
                                                                         "$id": "https://example.com/schemas/stretcher-config.schema.json",
                                                                         "title": "StretcherConfig",
                                                                         "description": "Configuration for the stretcher device. Defines positional limits for the left and right arms along the X axis and limits for the Y axis.",
                                                                         "type": "object",
                                                                         "properties": {
                                                                           "leftArmXMax": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Maximum X position limit for the left arm."
                                                                           },
                                                                           "leftArmXMin": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Minimum X position limit for the left arm."
                                                                           },
                                                                           "rightArmXMax": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Maximum X position limit for the right arm."
                                                                           },
                                                                           "rightArmXMin": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Minimum X position limit for the right arm."
                                                                           },
                                                                           "yMax": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Upper limit for the Y axis (maximum Y position)."
                                                                           },
                                                                           "yMin": {
                                                                             "type": "integer",
                                                                             "minimum": 0,
                                                                             "description": "Lower limit for the Y axis (minimum Y position)."
                                                                           },
                                                                           "minDistanceBetweenArmMounts": {
                                                                             "type": "integer",
                                                                             "description": "Minimum sum of both arms positions in steps."
                                                                           },
                                                                           "micrometersPerStep": {
                                                                             "type": "number",
                                                                             "minimum": 0,
                                                                             "description": "Number of micrometers per step for the stretcher device."
                                                                           },
                                                                           "gapBetweenArmsRange": {
                                                                             "type": "number",
                                                                             "description": "The gap between the range of the two arms in micrometers."
                                                                           },
                                                                           "gapThreshold": {
                                                                             "type": "number",
                                                                             "description": "Threshold value for the gap between the arms in micrometers."
                                                                           },
                                                                           "leftMembraneBracketSize": {
                                                                             "type": "number",
                                                                             "description": "The Size of the left membrane bracket in micrometers measured from the center of the arm to the edge of the bracket."
                                                                           },
                                                                           "rightMembraneBracketSize": {
                                                                             "type": "number",
                                                                             "description": "The Size of the right membrane bracket in micrometers measured from the center of the arm to the edge of the bracket."
                                                                           },
                                                                           "allowAsymmetricCompletion": {
                                                                             "type": "boolean",
                                                                             "description": "Indicates whether asymmetric movement completion is allowed during the operation of the stretcher device."
                                                                           },
                                                                           "autoCorrectInvalidMovements": {
                                                                             "type": "boolean",
                                                                             "description": "Indicates whether invalid movements should be automatically corrected by the system."
                                                                           },
                                                                           "linearTimeFromSpeedPercentage": {
                                                                             "type": "boolean",
                                                                             "description": "Indicates the type of time calculation from the speed percentage."
                                                                           },
                                                                           "firmwareOverflowValue": {
                                                                             "type": "integer",
                                                                             "minimum": 1,
                                                                             "description": "The value that causes an overflow in the firmware."
                                                                           },
                                                                           "firmwareMinStepTime": {
                                                                             "type": "number",
                                                                             "minimum": 0,
                                                                             "description": "The minimum time per movement step used in firmware timing calculations."
                                                                           },
                                                                           "firmwareTimeBase": {
                                                                             "type": "number",
                                                                             "minimum": 0,
                                                                             "description": "The time base constant from the firmware motion profile calculation."
                                                                           },
                                                                           "firmwareLinearModeSpeedOffset": {
                                                                             "type": "integer",
                                                                             "description": "The linear motion mode offset value from the firmware."
                                                                           },
                                                                           "firmwareSinusoidalModeSpeedOffset": {
                                                                             "type": "integer",
                                                                             "description": "The maximum sinusoidal motion mode offset value from the firmware."
                                                                           }
                                                                         },
                                                                         "required": [
                                                                           "leftArmXMax",
                                                                           "leftArmXMin",
                                                                           "rightArmXMax",
                                                                           "rightArmXMin",
                                                                           "yMax",
                                                                           "yMin",
                                                                           "minDistanceBetweenArmMounts",
                                                                           "micrometersPerStep",
                                                                           "gapBetweenArmsRange",
                                                                           "gapThreshold",
                                                                           "leftMembraneBracketSize",
                                                                           "rightMembraneBracketSize",
                                                                           "allowAsymmetricCompletion",
                                                                           "autoCorrectInvalidMovements",
                                                                           "firmwareOverflowValue",
                                                                           "firmwareMinStepTime",
                                                                           "firmwareTimeBase",
                                                                           "firmwareLinearModeSpeedOffset",
                                                                           "firmwareSinusoidalModeSpeedOffset"
                                                                         ],
                                                                         "additionalProperties": false
                                                                       }
                                                                       """);
}