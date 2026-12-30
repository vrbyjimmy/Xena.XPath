// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
namespace Xena.XPath.Tests.Serialize;

/// <summary>
/// The HTML and XHTML output of fn:serialize: the version (4 or 5, the doctype of HTML5), doctype-public / doctype-system, escape-uri-attributes
/// (non-ASCII of a URI attribute escaped as UTF-8 %HH), include-content-type (the meta element written, an existing one replaced), namespaces undeclared.
/// </summary>
[TestClass]
public sealed class MarkupOptionsTest
{
    [TestMethod]
    [DataRow("serialize(parse-xml('<html><head><meta http-equiv=\"Content-Type\" content=\"x\"/><title>t</title></head><body><a href=\"a b/č?x=ř\">x</a></body></html>'), map{'method':'html','version':'4.0'})", "<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><title>t</title></head><body><a href=\"a b/%C4%8D?x=%C5%99\">x</a></body></html>")]
    [DataRow("serialize(parse-xml('<html><head><meta http-equiv=\"Content-Type\" content=\"x\"/></head><body/></html>'), map{'method':'html','version':'5.0','include-content-type':true()})", "<!DOCTYPE html><html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"></head><body></body></html>")]
    [DataRow("serialize(parse-xml('<html><body><a href=\"a b/č\">x</a></body></html>'), map{'method':'html','escape-uri-attributes':true()})", "<html><body><a href=\"a b/%C4%8D\">x</a></body></html>")]
    [DataRow("serialize(parse-xml('<html><body><a href=\"a b/č\">x</a></body></html>'), map{'method':'xhtml','escape-uri-attributes':false()})", "<html><body><a href=\"a b/č\">x</a></body></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'html','version':'4.01','doctype-public':'-//W3C//DTD HTML 4.01//EN','doctype-system':'http://www.w3.org/TR/html4/strict.dtd'})", "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><html><body></body></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'html','version':'4.01','doctype-system':'about:legacy-compat'})", "<!DOCTYPE html SYSTEM \"about:legacy-compat\"><html><body></body></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'html','version':'4.01','doctype-public':'-//W3C//DTD HTML 4.01//EN'})", "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\"><html><body></body></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'xhtml','doctype-public':'-//W3C//DTD XHTML 1.0 Strict//EN','doctype-system':'http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd'})", "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html><body/></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'html','version':'5.0'})", "<!DOCTYPE html><html><body></body></html>")]
    [DataRow("serialize(parse-xml('<html><body/></html>'), map{'method':'html','version':'x'})", "<html><body></body></html>")]
    [DataRow("serialize(parse-xml('<a xmlns=\"u\"><b xmlns=\"\"/></a>'), map{'method':'xml'})", "<a xmlns=\"u\"><b xmlns=\"\"/></a>")]
    [DataRow("serialize(parse-xml('<html><head><title>t</title></head></html>'), map{'method':'html','include-content-type':true()})", "<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><title>t</title></head></html>")]
    public void TheMarkupIsWrittenByTheParameters(string expr, string serialized)
    {
        Assert.AreEqual(serialized, XPathTestEval.EvalString(expr), expr);
    }
}
