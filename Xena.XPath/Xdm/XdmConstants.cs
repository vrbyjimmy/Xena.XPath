// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Xdm;

/// <summary>The namespaces the XDM knows (phoxtrot XdmConstants).</summary>
public static class XdmConstants
{
    /// <summary>The namespace URI of the <c>xml</c> prefix.</summary>
    public const string NsXml = "http://www.w3.org/XML/1998/namespace";

    /// <summary>The namespace URI of namespace declaration attributes.</summary>
    public const string NsXmlns = "http://www.w3.org/2000/xmlns/";

    /// <summary>The XML Schema namespace (<c>xs</c>).</summary>
    public const string NsXs = "http://www.w3.org/2001/XMLSchema";

    /// <summary>The XML Schema instance namespace (<c>xsi</c>).</summary>
    public const string NsXsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>The XPath functions namespace (<c>fn</c>).</summary>
    public const string NsFn = "http://www.w3.org/2005/xpath-functions";

    /// <summary>The XSLT namespace (<c>xsl</c>).</summary>
    public const string NsXsl = "http://www.w3.org/1999/XSL/Transform";
}
