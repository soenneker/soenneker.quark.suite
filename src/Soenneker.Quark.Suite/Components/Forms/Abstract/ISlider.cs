using System;
using Microsoft.AspNetCore.Components;

using Soenneker.Bradix;

namespace Soenneker.Quark;

/// <summary>
/// Represents a range slider component for selecting a numeric value within a range.
/// </summary>
public interface ISlider : IMultipleAutoSaveInput<double, double[]>
{
    /// <summary>Minimum distance between adjacent thumbs in steps.</summary>
    double MinStepsBetweenThumbs { get; set; }

    /// <summary>Reverse the direction of increasing values.</summary>
    bool Inverted { get; set; }

    /// <summary>Prevent one thumb from crossing another.</summary>
    bool PreserveThumbOrder { get; set; }

    /// <summary>Accessible names in thumb order.</summary>
    string[]? ThumbLabels { get; set; }

    /// <summary>Reports all values when an interaction finishes.</summary>
    EventCallback<double[]> OnValueCommit { get; set; }

    /// <summary>
    /// Gets or sets the current value of the slider.
    /// </summary>
    double SliderValue { get; set; }


    /// <summary>
    /// Gets or sets the current collection of slider thumb values.
    /// </summary>
    double[]? Values { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the thumb values change.
    /// </summary>
    EventCallback<double[]> ValuesChanged { get; set; }


    /// <summary>
    /// Gets or sets the minimum value of the slider range.
    /// </summary>
    double Min { get; set; }

    /// <summary>
    /// Gets or sets the maximum value of the slider range.
    /// </summary>
    double Max { get; set; }

    /// <summary>
    /// Gets or sets the step increment for the slider value.
    /// </summary>
    double Step { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked When the value changes.
    /// </summary>
    EventCallback<double> SliderValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the slider orientation.
    /// </summary>
    Orientation Orientation { get; set; }
}
