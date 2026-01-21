using Newtonsoft.Json.Schema;

namespace Stretcher.Constant;

/// <summary>
///     Contains the JSON schema definition for the Stretcher configuration.
/// </summary>
public static class JsonSchema
{
    /// <summary>
    ///   JSON schema for validating the Stretcher configuration.
    ///   Ensures that the configuration adheres to the defined structure and constraints.
    /// </summary>
    public static readonly JSchema StretcherConfigSchema = JSchema.Parse("""
    {
      "$schema": "https://json-schema.org/draft/2020-12/schema",
      "$id": "https://example.com/schemas/stretcher-config.schema.json",
      "title": "StretcherConfig",
      "description": "Configuration for the stretcher device. Defines positional limits for the left and right arms along the X axis and limits for the Y axis.",
      "type": "object",
      "properties": {
        "LeftArmXMax": {
          "type": "integer",
          "minimum": 0,
          "description": "Maximum X position limit for the left arm."
        },
        "LeftArmXMin": {
          "type": "integer",
          "minimum": 0,
          "description": "Minimum X position limit for the left arm."
        },
        "RightArmXMax": {
          "type": "integer",
          "minimum": 0,
          "description": "Maximum X position limit for the right arm."
        },
        "RightArmXMin": {
          "type": "integer",
          "minimum": 0,
          "description": "Minimum X position limit for the right arm."
        },
        "YMax": {
          "type": "integer",
          "minimum": 0,
          "description": "Upper limit for the Y axis (maximum Y position)."
        },
        "YMin": {
          "type": "integer",
          "minimum": 0,
          "description": "Lower limit for the Y axis (minimum Y position)."
        }
      },
      "required": [
        "LeftArmXMax",
        "LeftArmXMin",
        "RightArmXMax",
        "RightArmXMin",
        "YMax",
        "YMin"
      ],
      "additionalProperties": false
    }
    """);
}